#!/usr/bin/env bash
# Enforces: the simulation core gives the same bits on every machine and thread count (design §5.2, §6).
# Fails when any .fs file of Src/Business.FinancialServices.MonteCarlo other than DeterministicMath.fs uses
# the platform math library's transcendental functions (Math.Exp, Math.Log, Math.Pow, MathF., fused
# multiply-add, a float **, F#'s exp/log/log10), hardware vectors, System.Random, or a module-level
# `let mutable` (static mutable state shared between Lives). `//` comments are ignored. It is a grep, so it
# errs toward false alarms; a deliberate exception goes in ALLOW below as "file:pattern", with its reason.
set -u
cd "$(dirname "$0")/.."

core=Src/Business.FinancialServices.MonteCarlo
if [[ ! -d "$core" ]]; then
    echo "No $core — nothing to check."
    exit 2
fi

ALLOW=(
)

patterns=(
    'Math\.Exp' 'Math\.Log' 'Math\.Pow' 'MathF\.' 'Math\.FusedMultiplyAdd' '\*\*'
    '(^|[^A-Za-z0-9_.])exp[ (]' '(^|[^A-Za-z0-9_.])log[ (]' '(^|[^A-Za-z0-9_.])log10([^A-Za-z0-9_]|$)'
    'Vector<' 'Vector128' 'Vector256' 'TensorPrimitives' 'System\.Random' 'new Random' '(^|[^A-Za-z0-9_.])Random\('
    '^let mutable' 'static[[:space:]]+let[[:space:]]+mutable' 'static member val'
)

status=0
while IFS= read -r file; do
    [[ "$(basename "$file")" == "DeterministicMath.fs" ]] && continue
    n=0
    while IFS= read -r line; do
        n=$((n + 1))
        code=$(sed -E 's#//.*$##; s#"([^"\\]|\\.)*"#""#g' <<<"$line")
        for p in "${patterns[@]}"; do
            if grep -Eq -- "$p" <<<"$code"; then
                allowed=0
                for a in "${ALLOW[@]}"; do
                    [[ "$file:$p" == "$a" ]] && allowed=1
                done
                if [[ $allowed -eq 0 ]]; then
                    echo "$file:$n: matches $p: $line"
                    status=1
                fi
            fi
        done
    done < "$file"
done < <(find "$core" -name '*.fs' -not -path '*/obj/*' -not -path '*/bin/*' | sort)

exit $status
