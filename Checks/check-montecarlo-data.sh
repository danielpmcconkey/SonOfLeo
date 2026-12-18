#!/usr/bin/env bash
# Enforces: the simulator's embedded data files say what the Markdown data documents say
# (design §7.4). Fails when
#   - a document's SHA-256 (line endings read as LF) differs from the hash recorded in its
#     derived file, or a version string differs from the document's header;
#   - a rules row's value differs from the Markdown cell, code block or text its `md` locator
#     names, or its rule, rounding, derivation parameters, source, "not checked" or ✔ marks
#     disagree with the document;
#   - the rules file's row ids differ from the list below, or its "not checked" rows differ from
#     design §7.2's list;
#   - a table's flag, rounding or count differs from the document's literal;
#   - a Markdown table row or code block of the rules document is claimed by no row or table
#     and is not in the allowlist below;
#   - an Assumption Set value, convention or "filled" mark differs from the Summary table;
#   - the market history CSV's hash, months or check values differ from its version file and
#     MarketHistory.md;
#   - the core project does not embed the three derived files and the CSV.
# The rows' `md` locators exist only for this check; the simulator ignores them.
set -u
cd "$(dirname "$0")/.."

core=Src/Business.FinancialServices.MonteCarlo
if [[ ! -d "$core" ]]; then
    echo "No $core — nothing to check."
    exit 2
fi

python3 - "$core" <<'PY'
import glob, hashlib, json, os, re, sys

core = sys.argv[1]
problems = []
def fail(msg): problems.append(msg)

def sha_lf(path):
    return hashlib.sha256(open(path, 'rb').read().replace(b'\r\n', b'\n')).hexdigest()

def read(path):
    return open(path, encoding='utf-8').read().replace('\r\n', '\n')

def norm(s):
    s = s.replace('✔', '').replace('*', '').replace('`', '')
    return re.sub(r'\s+', ' ', s).strip()

NUM = re.compile(r'[−-]?\d[\d,]*(?:\.\d+)?½?|½')
def to_float(tok):
    tok = tok.replace(',', '').replace('−', '-')
    half = tok.endswith('½')
    tok = tok.rstrip('½')
    v = float(tok) if tok not in ('', '-') else 0.0
    return v + 0.5 if half else v
def numbers(s):
    return [to_float(t) for t in NUM.findall(norm(s))]

WORDS = {'zero': 0, 'one': 1, 'two': 2, 'three': 3, 'four': 4, 'five': 5, 'ten': 10}
def literal_value(lit):
    """(value, is_percent) of a literal: a fraction of 1%, a number word, else its last number."""
    m = re.search(r'(\d+)/(\d+) of 1%', lit)
    if m:
        return int(m.group(1)) / int(m.group(2)) / 100, True
    for w, v in WORDS.items():
        if re.search(r'\b' + w + r'\b', lit):
            return float(v), False
    toks = list(NUM.finditer(lit))
    if not toks:
        return None, False
    last = toks[-1]
    pct = lit[last.end():last.end() + 1] == '%'
    v = to_float(last.group(0))
    return (v / 100 if pct else v), pct

def close(a, b):
    return abs(a - b) <= 1e-9 * max(1.0, abs(a), abs(b))

# ---------- Markdown structure ----------
def sections(md):
    out, cur, buf = {}, None, []
    for line in md.split('\n'):
        m = re.match(r'^#{2,3} (\d+(?:\.\d+)?)\.? ', line)
        if m or re.match(r'^#{1,3} ', line):
            if cur is not None:
                out[cur] = '\n'.join(buf)
            cur, buf = (m.group(1) if m else None), []
            continue
        buf.append(line)
    if cur is not None:
        out[cur] = '\n'.join(buf)
    return out

def tables_of(text):
    tables, cur = [], []
    for line in text.split('\n'):
        if line.startswith('|'):
            cur.append([c.strip() for c in line.strip().strip('|').split('|')])
        elif cur:
            tables.append(cur); cur = []
    if cur:
        tables.append(cur)
    out = []
    for t in tables:
        header = [norm(c) for c in t[0]]
        out.append({'header': header, 'rows': [r for r in t[2:]]})
    return out

def blocks_of(text):
    return re.findall(r'```\n(.*?)```', text, re.S)

def block_pairs(block):
    out = {}
    for k, v in re.findall(r'(\d+(?:-\d+|\+)?),([\d.]+)', block):
        out[k] = float(v)
    return out

def expand(pairs):
    out = {}
    for k, v in pairs.items():
        if '-' in k:
            a, b = map(int, k.split('-'))
            for y in range(a, b + 1):
                out[y] = v
        elif not k.endswith('+'):
            out[int(k)] = v
    return out

def find_row(table, label):
    for r in table['rows']:
        if norm(r[0]) == norm(label):
            return r
    return None

# ---------- rules ----------
rules_md_path = 'Specs/Data/MonteCarloRules.md'
rules_files = glob.glob(f'{core}/RulesData/rules-*.json')
if len(rules_files) != 1:
    fail(f'expected one rules file under {core}/RulesData, found {len(rules_files)}')
    rules_files = rules_files[:1]
rules_md = read(rules_md_path)
secs = sections(rules_md)
tabs = {k: tables_of(v) for k, v in secs.items()}
blks = {k: blocks_of(v) for k, v in secs.items()}
used_rows = set()      # (section, table index, normalised label)
used_blocks = set()    # (section, block index)
claimed_not_checked = set()

def cell(where, sec, ti, label, column):
    if sec not in tabs or ti >= len(tabs[sec]):
        fail(f'{where}: no table {ti} in section {sec}'); return None, None
    t = tabs[sec][ti]
    r = find_row(t, label)
    if r is None:
        fail(f'{where}: no row "{label}" in section {sec} table {ti}'); return None, None
    used_rows.add((sec, ti, norm(label)))
    if norm(column) not in t['header']:
        fail(f'{where}: no column "{column}" in section {sec} table {ti}'); return r, None
    return r, r[t['header'].index(norm(column))]

def check_literal_in(where, haystack, lit):
    if norm(lit) not in norm(haystack):
        fail(f'{where}: "{lit}" not found in the document')
        return False
    return True

# The document's rule literal for a row, and the rule it means. A literal a section uses for a row
# that states its own method means that method there.
RULE_OF_LITERAL = {
    'CPI': 'CPI', 'Chained': 'Chained', 'Wage': 'Wage', 'Frozen': 'Frozen', 'Scheduled': 'Scheduled',
    'Trend': 'Trend', 'CPI from 2028': 'CPI', 'default': 'Frozen', 'for reference': 'Frozen',
    "Its default is Part B's": 'Frozen', 'no effect': 'Frozen',
    'MFJ = 2× single': 'IrmaaMfjFromSingle',
    'multiples of the projected premiums': 'IrmaaSurchargeMultiple',
}
RULE_OF_LITERAL_IN = {('8.4', 'CPI'): 'ColaSeptToSept', ('8.1', 'Wage'): 'BendPointsFromAwi',
                      ('8.3', 'Wage'): 'WageBaseFromAwi'}
# The derivation parameters each named method must have read from the document.
PARAMETER_FIELDS = {'BendPointsFromAwi': {'baseAmount', 'awiAtBaseYear'},
                    'WageBaseFromAwi': {'baseAmount', 'awiBaseYear'},
                    'IrmaaSurchargeMultiple': {'ratio'}}
# Design §7.2: the rows of version 2027.1 that are "not checked".
EXPECTED_NOT_CHECKED = {'limits.electiveDeferral', 'limits.catchUp50', 'limits.catchUp60to63',
                        'limits.rothCatchUpWageThreshold'}
# Every row of the rules file, so a deleted or added row is seen (a row's label alone may be claimed
# by another row). A new rules version updates this list.
EXPECTED_ROW_IDS = {
    'federal.ordinaryBracket.mfj.10', 'federal.ordinaryBracket.single.10',
    'federal.ordinaryBracket.mfj.12', 'federal.ordinaryBracket.single.12',
    'federal.ordinaryBracket.mfj.22', 'federal.ordinaryBracket.single.22',
    'federal.ordinaryBracket.mfj.24', 'federal.ordinaryBracket.single.24',
    'federal.ordinaryBracket.mfj.32', 'federal.ordinaryBracket.single.32',
    'federal.ordinaryBracket.mfj.35', 'federal.ordinaryBracket.single.35',
    'federal.ordinaryBracket.mfj.37', 'federal.ordinaryBracket.single.37',
    'federal.standardDeduction.mfj', 'federal.standardDeduction.single',
    'federal.additionalDeduction65.married', 'federal.additionalDeduction65.unmarried',
    'federal.seniorDeduction.perPerson', 'federal.seniorDeduction.phaseOutRate',
    'federal.seniorDeduction.phaseOutThreshold.mfj',
    'federal.seniorDeduction.phaseOutThreshold.single', 'federal.capitalGainsBracket.mfj.0',
    'federal.capitalGainsBracket.single.0', 'federal.capitalGainsBracket.mfj.15',
    'federal.capitalGainsBracket.single.15', 'federal.capitalGainsBracket.mfj.20',
    'federal.capitalGainsBracket.single.20', 'federal.niit.rate', 'federal.niit.threshold.mfj',
    'federal.niit.threshold.single', 'federal.capitalLoss.ordinaryIncomeLimit',
    'federal.capitalLoss.ordinaryIncomeLimit.mfs', 'socialSecurityTaxation.baseAmount.mfj',
    'socialSecurityTaxation.baseAmount.single', 'socialSecurityTaxation.adjustedBaseAmount.mfj',
    'socialSecurityTaxation.adjustedBaseAmount.single', 'socialSecurityTaxation.tierOneRate',
    'socialSecurityTaxation.tierTwoRate', 'additionalTax.earlyDistribution.rate',
    'additionalTax.earlyDistribution.age', 'additionalTax.ruleOf55.age',
    'additionalTax.rothConversion.years', 'additionalTax.hsaNonQualified.rate',
    'additionalTax.hsaNonQualified.endsAtAge', 'limits.electiveDeferral', 'limits.catchUp50',
    'limits.catchUp60to63', 'limits.rothCatchUpWageThreshold', 'limits.hsa.selfOnly',
    'limits.hsa.family', 'limits.hsa.catchUp', 'limits.catchUp50.age',
    'limits.catchUp60to63.firstAge', 'limits.catchUp60to63.lastAge', 'limits.hsa.catchUp.age',
    'roth.qualified.age', 'roth.qualified.years', 'rental.depreciation.recoveryYears',
    'rental.passiveLoss.allowance', 'rental.passiveLoss.phaseOutRate',
    'rental.passiveLoss.phaseOutStart', 'rental.passiveLoss.phaseOutEnd', 'state.nc.rate',
    'state.nc.standardDeduction.mfj', 'state.nc.standardDeduction.single',
    'state.nc.constitutionalCeiling', 'socialSecurity.eligibilityAge',
    'socialSecurity.indexingYearOffset', 'socialSecurity.aime.years',
    'socialSecurity.aime.divisorMonths', 'socialSecurity.pia.firstRate',
    'socialSecurity.pia.secondRate', 'socialSecurity.pia.thirdRate',
    'socialSecurity.bendPoint.first', 'socialSecurity.bendPoint.second', 'socialSecurity.awi',
    'socialSecurity.wageBase', 'socialSecurity.cola',
    'socialSecurity.workerReduction.firstMonthsRate',
    'socialSecurity.workerReduction.firstMonths',
    'socialSecurity.workerReduction.furtherMonthsRate',
    'socialSecurity.delayedCredit.monthlyRate', 'socialSecurity.delayedCredit.endAge',
    'socialSecurity.delayedCredit.bornFromYear', 'socialSecurity.spousal.fractionOfWorkerPia',
    'socialSecurity.spousalReduction.firstMonthsRate',
    'socialSecurity.spousalReduction.firstMonths',
    'socialSecurity.spousalReduction.furtherMonthsRate', 'aca.eligibleIncome.minimum',
    'aca.eligibleIncome.maximum', 'aca.medicaidLine', 'aca.medicaidLine.underAge',
    'aca.povertyGuideline.size1', 'aca.povertyGuideline.size2', 'aca.povertyGuideline.size3',
    'aca.povertyGuideline.size4', 'aca.povertyGuideline.size5', 'aca.povertyGuideline.size6',
    'aca.povertyGuideline.size7', 'aca.povertyGuideline.size8',
    'aca.povertyGuideline.additionalPerson', 'medicare.partB.premium',
    'medicare.partB.deductible', 'medicare.partA.inpatientDeductible',
    'medicare.partD.basePremium', 'medicare.partD.deductible', 'medicare.partD.outOfPocketCap',
    'medicare.medicalTrendDefault', 'medicare.irmaa.threshold.single.1',
    'medicare.irmaa.threshold.single.2', 'medicare.irmaa.threshold.single.3',
    'medicare.irmaa.threshold.single.4', 'medicare.irmaa.threshold.single.5',
    'medicare.irmaa.threshold.mfj.1', 'medicare.irmaa.threshold.mfj.2',
    'medicare.irmaa.threshold.mfj.3', 'medicare.irmaa.threshold.mfj.4',
    'medicare.irmaa.threshold.mfj.5', 'medicare.irmaa.partB.surcharge.1',
    'medicare.irmaa.partD.surcharge.1', 'medicare.irmaa.partB.surcharge.2',
    'medicare.irmaa.partD.surcharge.2', 'medicare.irmaa.partB.surcharge.3',
    'medicare.irmaa.partD.surcharge.3', 'medicare.irmaa.partB.surcharge.4',
    'medicare.irmaa.partD.surcharge.4', 'medicare.irmaa.partB.surcharge.5',
    'medicare.irmaa.partD.surcharge.5', 'economic.realWageDifferential',
    'economic.awiGrowthReference',
}

def rounding_of(lit):
    """(mode, step) a rounding literal states."""
    l = norm(lit).lower()
    mode = 'Down' if 'down' in l else 'Nearest'
    if 'cent' in l:
        step = 0.01
    elif '0.1%' in l:
        step = 0.001
    elif m := re.search(r'\$([\d,]+(?:\.\d+)?)', l):
        step = float(m.group(1).replace(',', ''))
    elif 'dollar' in l:
        step = 1.0
    else:
        step = None
    return mode, step

def rounding_matches(rnd, lit):
    mode, step = rounding_of(lit)
    return rnd is not None and rnd['mode'] == mode and step is not None and close(rnd['to'], step)

for path in rules_files:
    rules = json.load(open(path, encoding='utf-8'))
    m = re.search(r'^# Monte Carlo — Rules Data, version (\S+)', rules_md, re.M)
    md_version = m.group(1) if m else None
    if rules.get('version') != md_version:
        fail(f'{path}: version {rules.get("version")} but {rules_md_path} says {md_version}')
    if f'**Version:** {md_version}' not in rules_md:
        fail(f'{rules_md_path}: the **Version:** line does not match the title')
    if os.path.basename(path) != f'rules-{rules.get("version")}.json':
        fail(f'{path}: file name does not carry its version')
    if rules.get('derivedFrom', {}).get('sha256') != sha_lf(rules_md_path):
        fail(f'{path}: {rules_md_path} has changed since the file was derived (SHA-256 differs); re-derive it')

    ids = [r['id'] for r in rules['rows']]
    for i in set(x for x in ids if ids.count(x) > 1):
        fail(f'rules row {i} appears more than once')
    idset = set(ids)
    units = {'Dollars', 'Percent', 'Years', 'Months', 'Count', 'Ratio'}
    rule_names = {'CPI', 'Chained', 'Wage', 'Frozen', 'Scheduled', 'Trend', 'ColaSeptToSept',
                  'BendPointsFromAwi', 'WageBaseFromAwi', 'IrmaaMfjFromSingle', 'IrmaaSurchargeMultiple'}

    for r in rules['rows']:
        rid, md, proj = r['id'], r.get('md', {}), r['projection']
        where = f'rules row {rid}'
        if r['unit'] not in units:
            fail(f'{where}: unknown unit {r["unit"]}')
        if proj['rule'] not in rule_names:
            fail(f'{where}: unknown rule {proj["rule"]}')
        for ref in ('awiRow', 'singleRow', 'premiumRow'):
            if proj.get(ref) is not None and proj[ref] not in idset:
                fail(f'{where}: {ref} {proj[ref]} is not a row')
        years = sorted(int(y) for y in r['values'])
        if years != list(range(years[0], years[-1] + 1)):
            fail(f'{where}: years are not contiguous')
        sec = md.get('section')
        if sec not in secs:
            fail(f'{where}: no section {sec}'); continue
        text = secs[sec]
        ti = md.get('table', 0)
        pct = r['unit'] == 'Percent'
        for y, v in r['values'].items():
            c = md.get('cells', {}).get(y)
            if c is not None:
                row_, raw = cell(f'{where} {y}', sec, ti, c['row'], c['column'])
                if raw is None:
                    continue
                if 'literal' in c:
                    if not check_literal_in(f'{where} {y}', raw, c['literal']):
                        continue
                    if 'sameAs' in c:
                        if not close(v, r['values'][c['sameAs']]):
                            fail(f'{where} {y}: {v} is not the {c["sameAs"]} value')
                        continue
                    lv, lpct = literal_value(c['literal'])
                    want = v if (lpct or not pct) else v * 100
                    if lv is None or not close(lv, want):
                        fail(f'{where} {y}: {v} but the document says "{c["literal"]}"')
                else:
                    nums = numbers(raw)
                    want = v * 100 if pct else v
                    if 'index' in c:
                        ok = len(nums) > c['index'] and close(nums[c['index']], want)
                    else:
                        ok = any(close(n, want) for n in nums)
                    if not ok:
                        fail(f'{where} {y}: {v} but the document cell is "{norm(raw)}"')
                marked = '✔' in raw
                if marked != (y in r.get('reRead', [])):
                    fail(f'{where} {y}: ✔ in the document is {marked}, reRead says {y in r.get("reRead", [])}')
            elif y in md.get('text', {}):
                lit = md['text'][y]
                if check_literal_in(f'{where} {y}', text, lit):
                    lv, lpct = literal_value(lit)
                    want = v if (lpct or not pct) else v * 100
                    if lv is None or not close(lv, want):
                        fail(f'{where} {y}: {v} but the document says "{lit}"')
            elif 'block' not in md:
                fail(f'{where} {y}: no locator in the document for this value')
        if 'block' in md:
            bi = md['block']
            if bi >= len(blks.get(sec, [])):
                fail(f'{where}: no code block {bi} in section {sec}')
            else:
                used_blocks.add((sec, bi))
                doc_vals = expand(block_pairs(blks[sec][bi]))
                mine = {int(y): v for y, v in r['values'].items()}
                if set(doc_vals) != set(mine):
                    fail(f'{where}: years differ from the code block in section {sec}')
                for y in sorted(set(doc_vals) & set(mine)):
                    if not close(doc_vals[y], mine[y]):
                        fail(f'{where} {y}: {mine[y]} but the code block says {doc_vals[y]}')
        if r.get('reRead') and ('block' in md or 'text' in md) and '✔' not in text:
            fail(f'{where}: reRead given but section {sec} carries no ✔')
        if 'after' in md:
            a = md['after']
            _, raw = cell(f'{where} after', sec, ti, a['row'], a['column'])
            if raw is not None and check_literal_in(f'{where} after', raw, a['literal']):
                lv, _ = literal_value(a['literal'])
                if proj.get('after') is None or not close(lv, proj['after']):
                    fail(f'{where}: after-value {proj.get("after")} but the document says "{a["literal"]}"')
        rule_lit = md.get('rule')
        if rule_lit:
            check_literal_in(f'{where} rule', text, rule_lit)
            meant = RULE_OF_LITERAL_IN.get((sec, rule_lit), RULE_OF_LITERAL.get(rule_lit))
            if meant is None:
                fail(f'{where}: rule literal "{rule_lit}" means no rule this check knows')
            elif proj['rule'] != meant:
                fail(f'{where}: rule {proj["rule"]} but the document says "{rule_lit}" ({meant})')
            # An amount in a table with a Projection column takes its rule from its own row's cell.
            amount_cells = [c for c in md.get('cells', {}).values() if 'literal' not in c]
            if amount_cells and sec in tabs and ti < len(tabs[sec]) and 'Projection' in tabs[sec][ti]['header']:
                t_ = tabs[sec][ti]
                r_ = find_row(t_, amount_cells[0]['row'])
                pc = r_[t_['header'].index('Projection')] if r_ else ''
                if norm(rule_lit) not in norm(pc):
                    fail(f'{where}: rule "{rule_lit}" is not in the row\'s Projection cell "{norm(pc)}"')
        elif not (proj['rule'] == 'Frozen' and md.get('ruleNote')):
            fail(f'{where}: no rule literal from the document')
        if proj['rule'] == 'IrmaaMfjFromSingle' and proj.get('singleRow') != rid.replace('.mfj.', '.single.'):
            fail(f'{where}: derived from {proj.get("singleRow")}, not its own tier\'s single threshold')
        if proj['rule'] == 'IrmaaSurchargeMultiple':
            want_premium = 'medicare.partB.premium' if '.partB.' in rid else 'medicare.partD.basePremium'
            if proj.get('premiumRow') != want_premium:
                fail(f'{where}: a multiple of {proj.get("premiumRow")}, not {want_premium}')
        rnd = proj.get('rounding')
        if rnd:
            lit = md.get('rounding')
            if lit:
                if check_literal_in(f'{where} rounding', text, lit):
                    l = norm(lit).lower()
                    if (rnd['mode'] == 'Down') != ('down' in l):
                        fail(f'{where}: rounding mode {rnd["mode"]} but the document says "{lit}"')
                    to = rnd['to']
                    step_ok = ('cent' in l) if to == 0.01 else ('0.1%' in l) if to == 0.001 else (f'${to:,.0f}' in l if to >= 1 else f'${to:.2f}' in l)
                    if not step_ok:
                        fail(f'{where}: rounding step {to} but the document says "{lit}"')
            elif not md.get('roundingNote'):
                fail(f'{where}: rounding {rnd} has neither a document literal nor a roundingNote')
        for part in re.split(r';\s*', r['source']):
            part = part.strip().rstrip('.')
            if part and norm(part) not in norm(text):
                fail(f'{where}: source "{part}" not found in section {sec}')
        if md.get('notChecked') and r['checked'] is not False:
            fail(f'{where}: the document marks it "not checked" but checked is {r["checked"]}')
        if r['checked'] is False:
            nc = md.get('notChecked')
            if not nc or not check_literal_in(f'{where} not checked', text, nc) or 'not checked' not in nc:
                fail(f'{where}: checked is false but no "not checked" literal from the document')
            if not r.get('checkedNote'):
                fail(f'{where}: checked is false without a checkedNote')
            claimed_not_checked.add(sec)
        covered = set()
        for p in md.get('parameters', []):
            ps = p.get('section', sec)
            if 'row' in p:
                _, raw = cell(f'{where} parameter', ps, p.get('table', 0), p['row'], p['column'])
                found = raw is not None and check_literal_in(f'{where} parameter', raw, p['literal'])
            else:
                found = check_literal_in(f'{where} parameter', secs.get(ps, ''), p['literal'])
            field = p.get('field')
            if not field:
                fail(f'{where}: parameter "{p["literal"]}" names no field'); continue
            covered.add(field)
            if not found:
                continue
            if field == 'ratio':
                m = re.search(r'([\d.]+)(?:/([\d.]+))?', p['literal'])
                num, den = float(m.group(1)), float(m.group(2) or 1)
                if not (close(num, proj.get('numerator') or 0) and close(den, proj.get('denominator') or 0)):
                    fail(f'{where}: {proj.get("numerator")}/{proj.get("denominator")} but the document says "{p["literal"]}"')
            elif field == 'awiAtBaseYear':
                lv, _ = literal_value(p['literal'])
                awi = next((x for x in rules['rows'] if x['id'] == proj.get('awiRow')), None)
                at = awi['values'].get(str(proj.get('awiBaseYear'))) if awi else None
                if at is None or not close(lv, at):
                    fail(f'{where}: AWI({proj.get("awiBaseYear")}) is {at} but the document divides by "{p["literal"]}"')
            elif field in ('baseAmount', 'awiBaseYear'):
                lv, _ = literal_value(p['literal'])
                if proj.get(field) is None or not close(lv, proj[field]):
                    fail(f'{where}: {field} {proj.get(field)} but the document says "{p["literal"]}"')
            else:
                fail(f'{where}: parameter field {field} is not one this check knows')
        missing = PARAMETER_FIELDS.get(proj['rule'], set()) - covered
        if missing:
            fail(f'{where}: no document literal for {", ".join(sorted(missing))}')

    not_checked = {r['id'] for r in rules['rows'] if r['checked'] is False}
    if not_checked != EXPECTED_NOT_CHECKED:
        fail(f'rules rows marked checked: false are {sorted(not_checked)}, but design §7.2 lists {sorted(EXPECTED_NOT_CHECKED)}')
    if idset != EXPECTED_ROW_IDS:
        for i in sorted(EXPECTED_ROW_IDS - idset):
            fail(f'rules row {i} is missing (a new rules version must update EXPECTED_ROW_IDS)')
        for i in sorted(idset - EXPECTED_ROW_IDS):
            fail(f'rules row {i} is not expected (a new rules version must update EXPECTED_ROW_IDS)')

    # ---- tables ----
    T = rules['tables']
    # What a table's literal means for a flag the simulator reads.
    FLAG_OF_LITERAL = {'None': False, 'Repealed from January 2024': False, 'No cap, from 2026': False,
                       'Deducted in full': True, 'Yes, since 2023-12-01': True, 'Not modelled:': False,
                       'Federal AGI': 'FederalAgi'}
    def table_md(name, items, table=None, fields=()):
        covered = set()
        for it in items:
            s = it['section']
            if 'row' in it:
                _, raw = cell(f'table {name}', s, it.get('table', 0), it['row'], it['column'])
                found = raw is not None and check_literal_in(f'table {name}', raw, it['literal'])
            else:
                found = check_literal_in(f'table {name}', secs.get(s, ''), it['literal'])
            if 'not checked' in it['literal']:
                claimed_not_checked.add(s)
            field = it.get('field')
            if field is None:
                continue
            covered.add(field)
            if not found:
                continue
            have = table.get(field) if table is not None else None
            lit = it['literal']
            if field.endswith('Rounding'):
                if not rounding_matches(have, lit):
                    fail(f'table {name}: {field} {have} but the document says "{lit}"')
            elif field.endswith('LagYears') or field.endswith('lookbackYears') or field == 'lookbackYears':
                ys = [int(y) for y in re.findall(r'\b(\d{4})\b', lit)]
                want = ys[1] - ys[0] if len(ys) == 2 else 1 if 'prior year' in lit else literal_value(lit)[0]
                if want is None or have != want:
                    fail(f'table {name}: {field} {have} but the document says "{lit}"')
            elif lit in FLAG_OF_LITERAL:
                if have != FLAG_OF_LITERAL[lit]:
                    fail(f'table {name}: {field} {have} but the document says "{lit}"')
            else:
                fail(f'table {name}: no meaning known for "{lit}" ({field})')
        for f in fields:
            if f not in covered:
                fail(f'table {name}: {f} has no document literal')

    for name in ('ordinaryBrackets', 'capitalGainsBrackets'):
        for e in T[name]:
            lab = e['md']['row']
            if not close(float(lab.rstrip('%')) / 100, e['rate']):
                fail(f'table {name}: rate {e["rate"]} labelled {lab}')
            for k in ('mfjRow', 'singleRow'):
                if e[k] not in idset:
                    fail(f'table {name}: {e[k]} is not a row')
            find_row(tabs[e['md']['section']][0], lab) or fail(f'table {name}: no row {lab}')

    # RMD age, §4.1
    t = tabs['4.1'][0]
    for b in T['rmdAge']:
        r_ = find_row(t, b['label'])
        if r_ is None:
            fail(f'table rmdAge: no row {b["label"]}'); continue
        used_rows.add(('4.1', 0, norm(b['label'])))
        if not close(numbers(r_[1])[0], b['age']):
            fail(f'table rmdAge {b["label"]}: age {b["age"]} but the document says {r_[1]}')
        if ('Proposed' in r_[2]) != b['proposed']:
            fail(f'table rmdAge {b["label"]}: proposed flag differs')
        lab = norm(b['label'])
        if m := re.fullmatch(r'before (\d{4}-\d{2}-\d{2})', lab):
            ok = b['bornOnOrAfter'] is None and b['bornOnOrBefore'] is not None and b['bornOnOrBefore'] < m.group(1)
        elif m := re.fullmatch(r'(\d{4}-\d{2}-\d{2}) – (\d{4}-\d{2}-\d{2})', lab):
            ok = (b['bornOnOrAfter'], b['bornOnOrBefore']) == (m.group(1), m.group(2))
        elif m := re.fullmatch(r'(\d{4}) – (\d{4})', lab):
            ok = (b['bornOnOrAfter'], b['bornOnOrBefore']) == (f'{m.group(1)}-01-01', f'{m.group(2)}-12-31')
        elif m := re.fullmatch(r'(\d{4})', lab):
            ok = (b['bornOnOrAfter'], b['bornOnOrBefore']) == (f'{lab}-01-01', f'{lab}-12-31')
        elif m := re.fullmatch(r'(\d{4}) or later', lab):
            ok = b['bornOnOrAfter'] == f'{m.group(1)}-01-01' and b['bornOnOrBefore'] is None
        else:
            ok = False
        if not ok:
            fail(f'table rmdAge {b["label"]}: birth-date bounds do not match the label')
    if len(T['rmdAge']) != len(t['rows']):
        fail('table rmdAge: row count differs from §4.1')

    # Uniform Lifetime, §4.2
    t = tabs['4.2'][0]
    doc_ul, open_from = {}, None
    for r_ in t['rows']:
        for i in range(0, len(r_) - 1, 2):
            if r_[i]:
                if r_[i].endswith('+'):
                    open_from = (int(r_[i][:-1]), float(r_[i + 1]))
                else:
                    doc_ul[r_[i]] = float(r_[i + 1])
        used_rows.add(('4.2', 0, norm(r_[0])))
    ul = T['uniformLifetime']
    if ul['divisors'] != doc_ul or (ul['openFrom'], ul['openDivisor']) != open_from:
        fail('table uniformLifetime differs from §4.2')

    # Full retirement age, §8.5 table 0
    t = tabs['8.5'][0]
    fra = T['fullRetirementAge']
    for b in fra['bands']:
        r_ = find_row(t, b['label'])
        if r_ is None:
            fail(f'table fullRetirementAge: no row {b["label"]}'); continue
        used_rows.add(('8.5', 0, norm(b['label'])))
        m = re.fullmatch(r'(\d+)(?: and (\d+) months)?', norm(r_[1]))
        if not m or int(m.group(1)) * 12 + int(m.group(2) or 0) != b['ageMonths']:
            fail(f'table fullRetirementAge {b["label"]}: {b["ageMonths"]} months but the document says {r_[1]}')
        lab = norm(b['label'])
        if m := re.fullmatch(r'(\d{4}) or earlier', lab): ok = (b['bornFromYear'], b['bornToYear']) == (None, int(m.group(1)))
        elif m := re.fullmatch(r'(\d{4}) or later', lab): ok = (b['bornFromYear'], b['bornToYear']) == (int(m.group(1)), None)
        elif m := re.fullmatch(r'(\d{4}) – (\d{4})', lab): ok = (b['bornFromYear'], b['bornToYear']) == (int(m.group(1)), int(m.group(2)))
        elif re.fullmatch(r'\d{4}', lab): ok = (b['bornFromYear'], b['bornToYear']) == (int(lab), int(lab))
        else: ok = False
        if not ok:
            fail(f'table fullRetirementAge {b["label"]}: birth years do not match the label')
    if len(fra['bands']) != len(t['rows']):
        fail('table fullRetirementAge: row count differs from §8.5')
    if fra['bornOnJanuaryFirstTakesPreviousYear'] != ('born on January 1 takes the previous year' in norm(secs['8.5'])):
        fail('table fullRetirementAge: the January 1 rule differs from §8.5')

    # Age curve, §9.5
    used_blocks.add(('9.5', 0))
    pairs = block_pairs(blks['9.5'][0])
    doc_ac = {str(k): v for k, v in expand(pairs).items()}
    opens = [(int(k[:-1]), v) for k, v in pairs.items() if k.endswith('+')]
    ac = T['ageCurve']
    if ac['ratios'] != doc_ac or [(ac['openFrom'], ac['openRatio'])] != opens:
        fail('table ageCurve differs from §9.5')
    if ac['reRead'] != ('Default column ✔' in re.sub(r'\s+', ' ', secs['9.5'])):
        fail('table ageCurve: reRead differs from §9.5')

    # Payable fraction, §8.6
    used_blocks.add(('8.6', 0))
    doc_pf = [(int(k.split('-')[0]), int(k.split('-')[-1]), v) for k, v in block_pairs(blks['8.6'][0]).items()]
    mine_pf = [(p['fromYear'], p['toYear'], round(p['fraction'] * 100, 9)) for p in T['payableFraction']['points']]
    if doc_pf != mine_pf:
        fail('table payableFraction differs from §8.6')
    if 'Frozen at 65.0 after 2100' not in secs['8.6'] or T['payableFraction']['after'] != 'Frozen':
        fail('table payableFraction: the rule after 2100 differs from §8.6')
    if 'interpolate linearly' not in secs['8.6'] or T['payableFraction']['interpolation'] != 'Linear':
        fail('table payableFraction: interpolation differs from §8.6')

    # Applicable percentage, §9.2
    t = tabs['9.2'][0]
    ap = T['applicablePercentage']
    for b in ap['bands']:
        r_ = find_row(t, b['label'])
        if r_ is None:
            fail(f'table applicablePercentage: no row {b["label"]}'); continue
        used_rows.add(('9.2', 0, norm(b['label'])))
        lab = norm(b['label'])
        if m := re.fullmatch(r'under (\d+)', lab): ok = (b['fromPercentOfPoverty'], b['toPercentOfPoverty']) == (None, int(m.group(1)))
        elif m := re.fullmatch(r'(\d+) – (\d+)', lab): ok = (b['fromPercentOfPoverty'], b['toPercentOfPoverty']) == (int(m.group(1)), int(m.group(2)))
        else: ok = False
        if not ok:
            fail(f'table applicablePercentage {b["label"]}: bounds do not match the label')
        for y, col in (('2026', '2026 initial → final'), ('2027', '2027 initial → final')):
            raw = r_[t['header'].index(col)]
            nums = numbers(raw)
            want = [b['byYear'][y]['initial'] * 100, b['byYear'][y]['final'] * 100]
            got = nums if len(nums) == 2 else nums * 2
            if len(got) != 2 or not all(close(a, c) for a, c in zip(got, want)):
                fail(f'table applicablePercentage {b["label"]} {y}: {want} but the document says {norm(raw)}')
            if ('✔' in raw) != (y in ap['reRead']):
                fail(f'table applicablePercentage {b["label"]} {y}: ✔ differs from reRead')
    over = find_row(t, f'over {ap["noCreditAbovePercentOfPoverty"]}')
    if over is None or 'no credit' not in over[1]:
        fail('table applicablePercentage: the no-credit row differs from §9.2')
    else:
        used_rows.add(('9.2', 0, norm(over[0])))
    if ap['interpolationChecked'] is not False or not ap.get('checkedNote'):
        fail('table applicablePercentage: the interpolation is "not checked" in §9.2')
    table_md('applicablePercentage', ap['md'])

    for tier in T['irmaa']['tiers']:
        for k, v in tier.items():
            if k.endswith('Row') and v not in idset:
                fail(f'table irmaa: {v} is not a row')
    table_md('irmaa', T['irmaa']['md'], T['irmaa'], ('lookbackYears',))
    # A tier's threshold is in the tier when the band below it ends "< X", not "≤ X".
    t = tabs['10.2'][0]
    for k, tier in enumerate(T['irmaa']['tiers']):
        below = norm(t['rows'][k][0]) if k < len(t['rows']) else ''
        want = below.startswith('<')
        if not below[:1] in ('<', '≤') or tier['atThresholdInTier'] != want:
            fail(f'table irmaa tier {k + 1}: atThresholdInTier {tier["atThresholdInTier"]} but the band below it is "{below}"')
    if len(T['irmaa']['tiers']) != len(t['rows']) - 1:
        fail('table irmaa: tier count differs from §10.2')
    table_md('aca', T['aca']['md'], T['aca'], ('povertyGuidelineLagYears', 'excessAdvanceCreditRepaymentCapped'))
    table_md('socialSecurity', T['socialSecurity']['md'], T['socialSecurity'],
             ('indexedEarningsRounding', 'aimeRounding', 'piaRounding', 'monthlyBenefitRounding',
              'spousalDelayedCredits', 'wepGpoApply'))
    for code, st in T['states'].items():
        for k, v in st.items():
            if k.endswith('Row') and v not in idset:
                fail(f'table states.{code}: {v} is not a row')
        table_md(f'states.{code}', st['md'], st,
                 ('startingPoint', 'socialSecurityDeductedInFull', 'medicaidExpansion', 'revenueTriggeredCutsModelled'))

# Rows of the document that carry no value the simulator reads: a rule of law coded where it is
# used, a definition, or something the document says is not modelled.
ALLOW = {
    ('5', 0, 'Roth IRA withdrawal order'): 'ordering rule, coded where used',
    ('5', 0, 'Qualified distribution, Roth employer plan'): 'Roth earnings are never qualified (flags.md 1)',
    ('5', 0, 'Roth employer plan, non-qualified distribution'): 'pro-rata rule, coded where used',
    ('5', 0, 'Roth employer plan rolled to a Roth IRA'): 'rollover rule, coded where used',
    ('6', 0, 'MAGI for the phase-out'): 'definition, coded where used',
    ('6', 0, 'Disallowed loss'): 'carry rule, coded where used',
    ('6', 0, 'Full taxable disposition'): 'disposition rule, coded where used',
    ('8.1', 0, 'COLA'): 'timing rule, coded where used',
    ('8.5', 1, 'Attaining an age'): 'age rule, coded where used',
    ('8.5', 1, 'First month of a benefit claimed before FRA'): 'month rule, coded where used',
    ('8.5', 1, 'First month at or after FRA'): 'month rule, coded where used',
    ('9.3', 0, 'Credit'): 'formula, coded where used',
    ('9.3', 0, 'Household income (MAGI)'): 'definition, coded where used',
}
allowed = {(a, b, norm(c)) for a, b, c in ALLOW}
for sec, ts in tabs.items():
    for ti, t in enumerate(ts):
        for r_ in t['rows']:
            key = (sec, ti, norm(r_[0]))
            if key in used_rows or key in allowed:
                continue
            fail(f'{rules_md_path} §{sec} table {ti} row "{norm(r_[0])}" is claimed by no rules row or table')
for sec, bs in blks.items():
    for bi in range(len(bs)):
        if (sec, bi) not in used_blocks:
            fail(f'{rules_md_path} §{sec} code block {bi} is claimed by no rules row or table')
for sec, text in secs.items():
    if sec and 'not checked' in text and sec not in claimed_not_checked:
        fail(f'{rules_md_path} §{sec} marks something "not checked" that no row or table carries as checked: false')

# ---------- Assumption Sets ----------
as_md_path = 'Specs/Data/MonteCarloAssumptionSets.md'
as_md = read(as_md_path)
for path in glob.glob(f'{core}/AssumptionSets/assumption-sets-*.json'):
    a = json.load(open(path, encoding='utf-8'))
    m = re.search(r'^# Monte Carlo — Assumption Sets, version (\S+)', as_md, re.M)
    if not m or a.get('version') != m.group(1):
        fail(f'{path}: version {a.get("version")} differs from {as_md_path}')
    if os.path.basename(path) != f'assumption-sets-{a.get("version")}.json':
        fail(f'{path}: file name does not carry its version')
    if a.get('derivedFrom', {}).get('sha256') != sha_lf(as_md_path):
        fail(f'{path}: {as_md_path} has changed since the file was derived (SHA-256 differs); re-derive it')
    summary = re.search(r'## Summary\n(.*?)\n## ', as_md, re.S).group(1)
    t = tables_of(summary)[0]
    names = [norm(h) for h in t['header'][1:]]
    if [s['name'] for s in a['sets']] != names:
        fail(f'{path}: sets {[s["name"] for s in a["sets"]]} but the Summary has {names}')
    leaves = {
        'Stocks: return': ('stocks', 'return', True), 'Stocks: volatility': ('stocks', 'volatility', True),
        'Stocks: income yield': ('stocks', 'incomeYield', True), 'Bonds: return': ('bonds', 'return', True),
        'Bonds: volatility': ('bonds', 'volatility', True), 'Bonds: income yield': ('bonds', 'incomeYield', True),
        'Cash: return': ('cash', 'return', True), 'Inflation: rate': ('inflation', 'rate', True),
        'Inflation: volatility': ('inflation', 'volatility', True),
        'Inflation: monthly persistence': ('inflation', 'persistence', False),
        'Real cash spread (cash − inflation)': ('realCashSpread', None, True),
        'Correlation stock–bond': ('correlations', 'stockBond', False),
        'Correlation stock–inflation': ('correlations', 'stockInflation', False),
        'Correlation bond–inflation': ('correlations', 'bondInflation', False),
    }
    # A value the Summary marks "filled (current)" is filled from the outside source that the
    # "Current income yields" table names for it: the Source cell up to its quoted date.
    current = re.search(r'## Current income yields[^\n]*\n(.*?)(?=^## |\Z)', as_md, re.S | re.M)
    current_rows = tables_of(current.group(1))[0]['rows'] if current else []
    def outside_source(lab):
        key = 'dividend yield' if lab.startswith('Stocks') else 'SEC yield' if lab.startswith('Bonds') else None
        for row in current_rows:
            if key and key in norm(row[0]):
                return norm(row[2]).split(', "')[0]
        return None
    seen = set()
    for r_ in t['rows']:
        lab = norm(r_[0])
        if lab not in leaves:
            fail(f'{as_md_path} Summary row "{lab}" is not carried'); continue
        grp, key, is_pct = leaves[lab]
        for i, s in enumerate(a['sets']):
            raw = norm(r_[i + 1])
            leaf = s[grp] if key is None else s[grp][key]
            seen.add((s['name'], grp, key))
            where = f'{path} {s["name"]} {lab}'
            v = numbers(raw)[0]
            if not close(leaf['value'] * (100 if is_pct else 1), v):
                fail(f'{where}: {leaf["value"]} but the Summary says {raw}')
            conv = 'Geometric' if 'Geo' in raw else 'Arithmetic' if 'Arith' in raw else None
            if leaf.get('convention') != conv:
                fail(f'{where}: convention {leaf.get("convention")} but the Summary says {raw}')
            fm = re.search(r'filled \(([^)]*)\)', raw)
            filled = fm.group(1) if fm else None
            if filled == 'current':
                filled = outside_source(lab)
                if filled is None:
                    fail(f'{where}: filled (current), but the Current income yields table names no source for it')
            if leaf.get('filledFrom') != filled:
                fail(f'{where}: filledFrom {leaf.get("filledFrom")} but the Summary says {raw}')
            if ('approximate' in raw) != (leaf.get('note') == 'approximate'):
                fail(f'{where}: the approximate mark differs from the Summary')
    for s in a['sets']:
        for grp, v in s.items():
            if isinstance(v, dict) and 'value' not in v and grp != 'period':
                for key in v:
                    if (s['name'], grp, key) not in seen:
                        fail(f'{path} {s["name"]} {grp}.{key} is not in the Summary')
        if not close(s['realCashSpread']['value'], s['cash']['return']['value'] - s['inflation']['rate']['value']):
            fail(f'{path} {s["name"]}: real cash spread is not cash less inflation')
        sec = re.search(r'^## ' + re.escape(s['name']) + r'\n(.*?)(?=^## )', as_md, re.S | re.M)
        if not sec or norm(s['source']) not in norm(sec.group(1)):
            fail(f'{path} {s["name"]}: source not found in its section')
        if s.get('asOf') and f'as of {s["asOf"]}' not in norm(as_md):
            fail(f'{path} {s["name"]}: asOf {s["asOf"]} not in the document')
        if s.get('period') and f'{s["period"]["from"]} to {s["period"]["to"]}' not in norm(as_md):
            fail(f'{path} {s["name"]}: period not in the document')

# ---------- market history ----------
mh_md_path, csv_path = 'Specs/Data/MarketHistory.md', 'Specs/Data/MarketHistory.csv'
mh_md = read(mh_md_path)
vpath = f'{core}/MarketHistory/market-history.version.json'
if not os.path.exists(vpath):
    fail(f'{vpath} is missing')
else:
    v = json.load(open(vpath, encoding='utf-8'))
    m = re.search(r'^# Monte Carlo — Market History, version (\S+)', mh_md, re.M)
    if not m or v.get('version') != m.group(1):
        fail(f'{vpath}: version {v.get("version")} differs from {mh_md_path}')
    if v.get('derivedFrom', {}).get('sha256') != sha_lf(mh_md_path):
        fail(f'{vpath}: {mh_md_path} has changed since the file was written (SHA-256 differs)')
    if v.get('csvSha256') != sha_lf(csv_path):
        fail(f'{vpath}: {csv_path} has changed (SHA-256 differs); a new version needs a new version file')
    lines = read(csv_path).rstrip('\n').split('\n')
    if lines[0] != 'month,stock,bond,cash,inflation':
        fail(f'{csv_path}: unexpected header')
    body = lines[1:]
    if (v.get('firstMonth'), v.get('lastMonth'), v.get('months')) != (body[0][:7], body[-1][:7], len(body)):
        fail(f'{vpath}: months differ from {csv_path}')
    if f'Rows run {v.get("firstMonth")} to {v.get("lastMonth")}, {v.get("months"):,} months' not in norm(mh_md):
        fail(f'{mh_md_path}: the row span differs from {vpath}')
    for month, vals in re.findall(r'(\d{4}-\d{2}) is (?:stock )?([−\-\d., a-z]+?)\.(?:\s|$)', norm(mh_md)):
        nums = [to_float(x) for x in NUM.findall(vals)]
        row_ = next((l for l in body if l.startswith(month + ',')), None)
        if row_ is None or [float(x) for x in row_.split(',')[1:]] != nums:
            fail(f'{csv_path}: check values for {month} differ from {mh_md_path}')

# ---------- embedding ----------
proj = read(f'{core}/Business.FinancialServices.MonteCarlo.fsproj')
for needed in ('RulesData', 'AssumptionSets', 'market-history.version.json', 'MarketHistory.csv'):
    if not re.search(r'<EmbeddedResource Include="[^"]*' + re.escape(needed), proj):
        fail(f'{core}: the project does not embed {needed}')

for p in problems:
    print(p)
sys.exit(1 if problems else 0)
PY
