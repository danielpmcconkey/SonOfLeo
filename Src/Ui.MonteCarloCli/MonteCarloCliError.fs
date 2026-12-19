module Ui.MonteCarloCli.MonteCarloCliError

open App.Utility.IAppError

type MonteCarloCliError =
    | CliCommandMissing
    | CliCommandUnknown of string
    | CliOptionMissing of string * string
    | CliOptionRepeated of string
    | CliOptionUnknown of string * string
    | CliOptionValueInvalid of string * string * string
    | CliRunIdMissing of string

    interface IAppError with
        member this.DomainName = nameof MonteCarloCliError
        member this.CaseName = getUnionCaseName this
        member this.ToMessage() =
            match this with
            | CliCommandMissing -> "No command is given."
            | CliCommandUnknown command -> $"Unknown command: {command}"
            | CliOptionMissing(command, option) -> $"{command} needs {option}."
            | CliOptionRepeated option -> $"{option} is given more than once."
            | CliOptionUnknown(command, option) -> $"{command} does not take {option}."
            | CliOptionValueInvalid(option, value, expected) -> $"{option} is \"{value}\"; it must be {expected}."
            | CliRunIdMissing command -> $"{command} needs the id of a stored Run."

let toMessage (e: MonteCarloCliError) = (e :> IAppError).ToMessage()
