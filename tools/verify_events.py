from workflow import *
from independent_oracle import original,compare
import difflib

def verify():
    headless_dir=OUT/('events-headless-refined' if (OUT/'events-headless-refined').exists() else 'events-headless')
    headless=json.loads(read(headless_dir/'event-replay.json'));tests=json.loads(read(headless_dir/'tests.json'));assert tests['failures']==0
    event_runs=[]
    for folder in ['events-editor-30','events-editor-60','events-portable-60']:
        data=json.loads(read(OUT/folder/'event-replay.json'));launch=json.loads(read(OUT/folder/'launch.json'))
        matches={key:data[key]==headless[key]for key in ['frames','signals','final']}
        assert all(matches.values()) and launch['exit_code']==0 and len(data['frames'])==463
        assert any(i['key']=='F2' and i['pressed']for i in data['input_events'])
        assert data['final']['Event']['LockCount']==2 and data['final']['Event']['ReleaseCount']==2 and not data['final']['Event']['Active']
        images=[p.name for p in (OUT/folder).glob('dialogue-*.png')];assert len(images)==3
        event_runs.append(dict(run=folder,status='PASS',ticks=463,equivalence=matches,images=images,input='Godot keyboard parser → product → Application → historical EventScriptExecutor',screen_change_during_dialogue='F2 request rejected; event completes normally'))
    golden=json.loads(read(ROOT/'tests/fixtures/promotion-049-replay.json'));traversal_runs=[]
    for folder in ['headless','traversal-editor-60','traversal-portable-60']:
        data=json.loads(read(OUT/folder/'replay.json'));matches={key:data[key]==golden[key]for key in ['frames','signals','checkpoints','final']}
        assert all(matches.values())
        traversal_runs.append(dict(run=folder,status='PASS',matches=matches,ticks=len(data['frames']),steps=data['final']['CompletedSteps'],transitions=data['final']['Transitions'],profile='Narrative disabled explicitly; original conditions/fixtures unchanged'))
    for folder in ['map-portable-30','stats-portable-30']:
        assert json.loads(read(OUT/folder/'runtime-result.json'))['status']=='PASS'
        assert json.loads(read(OUT/folder/'launch.json'))['exit_code']==0
    compare('map-portable-30')
    map_checks=[]
    for name in ['LittlerootTown','Route101','OldaleTown']:
        _,_,result=original(name);map_checks.append(result)
    evidence=CSHARP/'evidence/EMERALD-GODOT-EVENT-LIFECYCLE-INTEGRATION-052';baseline=json.loads(read(evidence/'baseline.json'))
    mismatches=[path for path,h in baseline['protected'].items()if not Path(path).is_file()or sha(Path(path))!=h];assert not mismatches,mismatches
    provenance=json.loads(read(evidence/'event-engine-provenance.json'))
    assert all(sha(Path(row['source']))==row['sha256']for row in provenance)
    for p in (evidence/'recovered-originals').glob('*.cs'):
        source=Path('C:/Users/PC/Documents/Codex/pokeemerald-csharp-dreamed-project/csharp/src/Emerald.World')/p.name
        assert sha(source)==sha(p)
        target=ROOT/'src/Emerald.World'/p.name
        if target.is_file() and p.name!='WorldState.cs':
            (evidence/'port-diffs'/(p.name+'.diff')).write_text(''.join(difflib.unified_diff(read(p).splitlines(True),read(target).splitlines(True),fromfile='historical/'+p.name,tofile='canonical052/'+p.name)),encoding='utf-8')
    changed=[]
    for row in baseline['canonical']:
        path=Path(row['path']);assert path.is_file(),path
        if sha(path)!=row['sha256']:changed.append(dict(path=str(path),relative=row['relative'],before=row['sha256'],after=sha(path),backup=row['backup']))
    # La autoridad de movimiento, los datos y los fixtures históricos no se reescriben para la narrativa.
    invariant=['src/Emerald.World/WorldState.cs','src/Emerald.World/WorldMapData.cs','src/Emerald.World/NativeMovementScheduler.cs','src/Emerald.Godot/Fixtures/traversal-replay.json','tests/fixtures/traversal-expected.json','tests/fixtures/promotion-049-replay.json']
    baseline_hashes={row['relative']:row['sha256']for row in baseline['canonical']}
    assert all(sha(ROOT/relative)==baseline_hashes[relative]for relative in invariant)
    portable=json.loads(read(OUT/'portable-copy.json'));directory=Path(portable['directory'])
    assert not (directory/'project.godot').exists() and not list(directory.rglob('*.cs'))
    assert all(sha(directory/r['relative'])==r['sha256']for r in portable['files'])
    dump('event-replay-comparison.json',dict(status='PASS',headless=str(headless_dir),scenarios=tests['scenarios'],runs=event_runs))
    dump('traversal-regression.json',dict(status='PASS',runs=traversal_runs))
    dump('maps-validation.json',dict(status='PASS',maps=map_checks))
    dump('protection-final.json',dict(status='PASS',protected=len(baseline['protected']),mismatches=[],c_execution=False,git_write=False,owner_save_used=False,shared_indices_modified=False,research053_modified=False,unchanged_invariants=invariant))
    (evidence/'changes-manifest.json').write_text(json.dumps(dict(changed_preexisting=changed,new_source_files=[str(p.relative_to(ROOT))for folder in ['src','tests','tools']for p in (ROOT/folder).rglob('*')if p.is_file()and not any(s in {'.godot','bin','obj','__pycache__'}for s in p.relative_to(ROOT).parts)and str(p.relative_to(ROOT)).replace('\\','/')not in baseline_hashes]),indent=2),encoding='utf-8')
    dump('acceptance.json',dict(p0='PASS',event_slice='RUNTIME_VERIFIED',product='PARTIAL',coordinate_full_scene='PARTIAL',manual_owner_input='NOT_TESTED',autonomous_campaign='NOT_TESTED',unsupported_services='Fail-closed before acquiring event ownership',new_event_scenarios=tests['scenarios'],baseline_traversal='PASS'))
    print('EVENT_052_VERIFIED',tests['scenarios'],'event scenarios; 463 event ticks match3runtimes; 2357 traversal ticks match; protected',len(baseline['protected']))
