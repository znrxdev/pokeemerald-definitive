"""Source-backed asset closure from literal INCGFX/INCBIN declarations.
No C execution/preprocessing, pixel conversion or gameplay authority.
"""
from pathlib import Path
import hashlib,re
from .core import (Registry,Resource,ForgeError,MissingResourceError,IncompletePlanError,
    safe_relative,sha256,canonical_json,read_json,write_plan,bundle,trusted_workspace)


def require_unconditional(text, offset, description):
    # This reader has no C configuration profile. A unique declaration inside
    # an unresolved branch must not be mistaken for the active definition.
    masked = re.sub(r'/\*.*?\*/|//[^\n]*', lambda m: ''.join('\n' if c=='\n' else ' ' for c in m[0]), text, flags=re.S)
    depth = 0
    for line in masked[:offset].splitlines():
        if re.match(r'^\s*#\s*(if|ifdef|ifndef)\b',line): depth += 1
        elif re.match(r'^\s*#\s*endif\b',line):
            depth -= 1
            if depth < 0: raise ForgeError('Unbalanced asset condition: '+description)
    if depth: raise ForgeError('Unresolved conditional asset declaration: '+description)


def asset_plan(source: Path, definitions: list[str], symbols: list[str], extra_files: list[str] | None = None) -> dict:
    if bool(definitions) != bool(symbols) or (not definitions and not extra_files):
        raise ForgeError('require explicit definitions+symbols or a nonempty source-file selection')
    declarations={}
    parsed_hashes={}
    for relative in sorted(set(definitions)):
        path=safe_relative(source,relative)
        if not path.is_file():raise MissingResourceError(f'asset definition missing: {relative}')
        data=path.read_bytes();text=data.decode('utf-8')
        parsed_hashes[relative]=hashlib.sha256(data).hexdigest()
        pattern=r'\b(\w+)\s*(?:\[[^\]]*\])+\s*=\s*(INCGFX_\w+|INCBIN_\w+)\((.*?)\);'
        for match in re.finditer(pattern,text,re.S):
            name,macro,args=match.groups()
            if name not in symbols:continue
            require_unconditional(text,match.start(),relative+':'+name)
            if name in declarations:raise ForgeError(f'ambiguous source asset symbol: {name}')
            literals=re.findall(r'"([^"\n]+)"',args)
            files=[p for p in literals if '/' in p and not p.startswith('-')]
            if not files:raise ForgeError(f'asset symbol has no verified literal file path: {name}')
            declarations[name]={'symbol':name,'definition':relative,'macro':macro,'files':files,'arguments':literals}
        # Initializers are separate declarations too; ambiguity must never silently choose a branch.
        pattern_array=r'\b(\w+)\s*(?:\[[^\]]*\])+\s*=\s*\{(.*?)\};'
        for match in re.finditer(pattern_array,text,re.S):
            name,body=match.groups()
            if name not in symbols:continue
            require_unconditional(text,match.start(),relative+':'+name)
            if name in declarations:raise ForgeError(f'ambiguous source asset symbol: {name}')
            entries=list(re.finditer(r'(INCGFX_\w+|INCBIN_\w+)\((.*?)\)',body,re.S))
            literals=[p for entry in entries for p in re.findall(r'"([^"\n]+)"',entry.group(2))]
            paths=[p for p in literals if '/' in p and not p.startswith('-')]
            if not paths:raise ForgeError(f'array asset has no verified literal paths: {name}')
            declarations[name]={'symbol':name,'definition':relative,'macro':'LITERAL_ASSET_ARRAY','files':paths,'arguments':literals}
    absent=sorted(set(symbols)-set(declarations))
    if absent:raise MissingResourceError('source asset symbols not found: '+', '.join(absent))
    required=set(definitions)|set(extra_files or [])
    for row in declarations.values():required.update(row['files'])
    files=[]
    for relative in sorted(required):
        path=safe_relative(source,relative)
        if not path.is_file():raise MissingResourceError(f'original asset file unavailable: {relative}')
        digest=sha256(path)
        if relative in parsed_hashes and digest!=parsed_hashes[relative]:
            raise IncompletePlanError('Asset definition changed during projection: '+relative)
        files.append({'path':relative,'sha256':digest,'bytes':path.stat().st_size})
    result={'schema':1,'kind':'source-assets-065','definitions':sorted(set(definitions)),
        'symbols':sorted(set(symbols)),'extra_files':sorted(set(extra_files or [])),
        'declarations':[declarations[k] for k in sorted(declarations)],'files':files,
        'scope':'Literal source closure only; no C execution or unproven conversion/animation/render equivalence.'}
    result['plan_sha256']=hashlib.sha256(canonical_json(result).encode()).hexdigest()
    return result


def validate_asset_plan(path: Path, source: Path) -> dict:
    supplied=read_json(path)
    if not isinstance(supplied,dict) or supplied.get('schema')!=1 or supplied.get('kind')!='source-assets-065':
        raise ForgeError(f'invalid source asset plan: {path}')
    current=asset_plan(source,supplied.get('definitions',[]),supplied.get('symbols',[]),supplied.get('extra_files',[]))
    if canonical_json(current)!=canonical_json(supplied):
        raise IncompletePlanError(f'asset plan differs from current original definitions/hashes: {path}')
    return {'valid':True,'plan':current}


def bundle_assets(path: Path, source: Path, output: Path) -> dict:
    plan=validate_asset_plan(path,source)['plan']
    registry=Registry()
    for row in plan['files']:
        registry.add(Resource(row['path'],'source-asset',str(safe_relative(source,row['path']))))
    # Existing guarded bundler/manifest implementation; never patch a final bundle by hand.
    return bundle(registry,source,output,[row['path'] for row in plan['files']],trusted_workspace(),asset_plan_sha256=plan['plan_sha256'],expected_files=plan['files'])
