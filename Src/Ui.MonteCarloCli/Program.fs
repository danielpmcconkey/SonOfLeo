open System
open NodaTime.Text
open Ui.InterfaceBridge.Routes
open Ui.MonteCarloCli.MonteCarloCliError

// A thin dispatcher (design §2.1): it parses the command line and calls the matching MonteCarloRoutes function.
// Output goes to stdout with exit code 0, a Run's error to stderr with exit code 1 (Startup.run), and a command line
// it cannot read to stderr with the usage and exit code 2, before anything is read or run.

let usage =
    String.concat
        Environment.NewLine
        [ "Usage:"
          "  MonteCarloCli run --household <file> --report-dir <directory> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]... [--threads <n>]"
          "  MonteCarloCli rerun <run id> --report-dir <directory> [--threads <n>]"
          "  MonteCarloCli resume <run id> --report-dir <directory> [--threads <n>]"
          "  MonteCarloCli progress <run id> [--json]"
          "  MonteCarloCli report <run id> --report-dir <directory>"
          "  MonteCarloCli validate --household <file> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]..."
          "  MonteCarloCli estimate --household <file> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]... [--threads <n>]" ]

type private Command =
    | Run of reportDirectory: string * MonteCarloRoutes.RunOptions
    | Rerun of MonteCarloRoutes.RerunOptions
    | Resume of MonteCarloRoutes.ResumeOptions
    | Progress of runId: Guid * asJson: bool
    | Report of runId: Guid * reportDirectory: string
    | Validate of MonteCarloRoutes.RunOptions
    | Estimate of MonteCarloRoutes.RunOptions

let private repeatable = set [ "--alternate-rules" ]

// Each "--name value" pair, in order; a name given twice is refused unless it may repeat.
let rec private options (command: string) (allowed: Set<string>) (args: string list) (acc: (string * string) list) =
    match args with
    | [] -> Ok(List.rev acc)
    | name :: value :: rest when allowed.Contains name && not (value.StartsWith "--") ->
        if not (repeatable.Contains name) && acc |> List.exists (fun (n, _) -> n = name) then
            Error(CliOptionRepeated name)
        else
            options command allowed rest ((name, value) :: acc)
    | name :: _ when allowed.Contains name -> Error(CliOptionValueInvalid(name, "", "a value"))
    | other :: _ -> Error(CliOptionUnknown(command, other))

let private single (name: string) (given: (string * string) list) = given |> List.tryFind (fun (n, _) -> n = name) |> Option.map snd

let private required (command: string) (name: string) (given: (string * string) list) =
    match single name given with
    | Some value -> Ok value
    | None -> Error(CliOptionMissing(command, name))

let private threadsOf (given: (string * string) list) =
    match single "--threads" given with
    | None -> Ok Environment.ProcessorCount
    | Some text ->
        match Int32.TryParse text with
        | true, n when n >= 1 -> Ok n
        | _ -> Error(CliOptionValueInvalid("--threads", text, "a whole number of at least 1"))

let private asOfOf (given: (string * string) list) =
    match single "--as-of" given with
    | None -> Ok None
    | Some text ->
        let parsed = LocalDatePattern.Iso.Parse text
        if parsed.Success then Ok(Some parsed.Value) else Error(CliOptionValueInvalid("--as-of", text, "a date as yyyy-mm-dd"))

let private runIdOf (command: string) (text: string) =
    match Guid.TryParse text with
    | true, id -> Ok id
    | _ when text.StartsWith "--" -> Error(CliRunIdMissing command)
    | _ -> Error(CliOptionValueInvalid("the run id", text, "a Run's id"))

let private bind f r = Result.bind f r

let private runOptions (command: string) (given: (string * string) list) : Result<MonteCarloRoutes.RunOptions, MonteCarloCliError> =
    required command "--household" given
    |> bind (fun household ->
        asOfOf given
        |> bind (fun asOf ->
            threadsOf given
            |> Result.map (fun threads ->
                { householdPath = household
                  asOf = asOf
                  alternateRulesPaths = given |> List.filter (fun (n, _) -> n = "--alternate-rules") |> List.map snd
                  threads = threads })))

let private runFlags = set [ "--household"; "--report-dir"; "--as-of"; "--alternate-rules"; "--threads" ]

let private parse (args: string list) : Result<Command, MonteCarloCliError> =
    match args with
    | "run" :: rest ->
        options "run" runFlags rest []
        |> bind (fun given ->
            required "run" "--report-dir" given
            |> bind (fun directory -> runOptions "run" given |> Result.map (fun o -> Run(directory, o))))
    | "validate" :: rest ->
        options "validate" (set [ "--household"; "--as-of"; "--alternate-rules" ]) rest []
        |> bind (runOptions "validate")
        |> Result.map Validate
    | "estimate" :: rest ->
        options "estimate" (set [ "--household"; "--as-of"; "--alternate-rules"; "--threads" ]) rest []
        |> bind (runOptions "estimate")
        |> Result.map Estimate
    | "rerun" :: id :: rest ->
        runIdOf "rerun" id
        |> bind (fun runId ->
            options "rerun" (set [ "--report-dir"; "--threads" ]) rest []
            |> bind (fun given ->
                required "rerun" "--report-dir" given
                |> bind (fun directory ->
                    threadsOf given
                    |> Result.map (fun threads ->
                        Rerun
                            { rerunOf = runId
                              reportDirectory = directory
                              threads = threads }))))
    | "resume" :: id :: rest ->
        runIdOf "resume" id
        |> bind (fun runId ->
            options "resume" (set [ "--report-dir"; "--threads" ]) rest []
            |> bind (fun given ->
                required "resume" "--report-dir" given
                |> bind (fun directory ->
                    threadsOf given
                    |> Result.map (fun threads ->
                        Resume
                            { resumeRunId = runId
                              resumeReportDirectory = directory
                              resumeThreads = threads }))))
    | "progress" :: id :: rest ->
        runIdOf "progress" id
        |> bind (fun runId ->
            match rest with
            | [] -> Ok(Progress(runId, false))
            | [ "--json" ] -> Ok(Progress(runId, true))
            | "--json" :: other :: _
            | other :: _ -> Error(CliOptionUnknown("progress", other)))
    | "report" :: id :: rest ->
        runIdOf "report" id
        |> bind (fun runId ->
            options "report" (set [ "--report-dir" ]) rest []
            |> bind (required "report" "--report-dir")
            |> Result.map (fun directory -> Report(runId, directory)))
    | [ ("rerun" | "report" | "resume" | "progress") as command ] -> Error(CliRunIdMissing command)
    | command :: _ -> Error(CliCommandUnknown command)
    | [] -> Error CliCommandMissing

let private log (line: string) = eprintfn "%s" line

[<EntryPoint>]
let main args =
    match parse (Array.toList args) with
    | Error e ->
        eprintfn "%s" (toMessage e)
        eprintfn "%s" usage
        2
    | Ok command ->
        Ui.InterfaceBridge.Startup.run (fun () ->
            match command with
            | Run(directory, options) -> MonteCarloRoutes.run log directory options
            | Rerun options -> MonteCarloRoutes.rerun log options
            | Resume options -> MonteCarloRoutes.resume log options
            | Progress(runId, asJson) -> MonteCarloRoutes.progress runId asJson
            | Report(runId, directory) -> MonteCarloRoutes.report runId directory
            | Validate options -> MonteCarloRoutes.validate options
            | Estimate options -> MonteCarloRoutes.estimate options)
