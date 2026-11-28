"""Private preparation and no-replace publication on Windows/NTFS.

Transaction directories are retained on success and failure. No automatic cleanup.
This protocol protects cooperative writers; it is not an ACL security boundary.
"""
from pathlib import Path
import hashlib
import json
import os
import uuid


def checkpoint(phase, transaction, payload):
    """Named fault-injection seam; production has no environment-controlled hooks."""


def write_complete(path, data):
    with path.open('xb') as stream:
        stream.write(data)
        stream.flush()
        os.fsync(stream.fileno())


def json_bytes(value):
    return (json.dumps(value, indent=2, sort_keys=True) + '\n').replace('\n', os.linesep).encode('utf-8')


def _transaction(destination):
    from .core import ensure_trusted_output, WritePolicyError
    destination = ensure_trusted_output(Path(destination))
    if destination.exists():
        raise WritePolicyError(f'destination already exists: {destination}')
    directory = ensure_trusted_output(destination.parent / '.forge-transactions' / uuid.uuid4().hex)
    directory.mkdir(parents=True)
    write_complete(directory/'intent.json', json_bytes(dict(Schema=1,Destination=str(destination),State='PREPARING')))
    return destination, directory


def _record(directory, name, **values):
    # Do not mask the original exception if the volume itself failed.
    try:
        write_complete(directory/name, json_bytes(values))
    except OSError:
        pass


def publish_directory(destination, prepare):
    from .core import ensure_trusted_output, assert_safe_tree, WritePolicyError
    if os.name != 'nt':
        raise WritePolicyError('Directory publication requires reviewed Windows no-replace rename semantics')
    destination, transaction = _transaction(destination)
    payload = transaction/'payload'; payload.mkdir()
    try:
        checkpoint('prepared', transaction, payload)
        result = prepare(payload)
        assert_safe_tree(payload)
        checkpoint('validated', transaction, payload)
        ensure_trusted_output(destination)
        if destination.exists():
            raise WritePolicyError(f'destination appeared before publication: {destination}')
        # os.rename on Windows fails if the destination exists, including an
        # empty directory. Both paths have the same parent volume.
        os.rename(payload, destination)
        _record(transaction, 'published.json', State='PUBLISHED', Destination=str(destination))
        return result
    except BaseException as exc:
        _record(transaction, 'failure.json', State='FAILED', Type=type(exc).__name__, Error=str(exc))
        raise


def publish_json(value, destination):
    from .core import ensure_trusted_output, WritePolicyError
    data = json_bytes(value)  # Serialization failure creates nothing.
    destination, transaction = _transaction(destination)
    temporary = transaction/'payload.json'
    try:
        write_complete(temporary, data)
        ensure_trusted_output(destination)
        os.link(temporary, destination)  # Exclusive, complete, same-volume file.
        _record(transaction, 'published.json', State='PUBLISHED', Destination=str(destination))
    except FileExistsError as exc:
        _record(transaction, 'failure.json', State='FAILED', Error=str(exc))
        raise WritePolicyError(f'destination appeared before publish: {destination}') from exc
    except BaseException as exc:
        _record(transaction, 'failure.json', State='FAILED', Error=str(exc))
        raise


def publish_json_group(values, destination):
    from .core import safe_relative, validate_manifest, ForgeError
    # Serialize all members before the public directory can exist.
    members = {name:json_bytes(value) for name,value in values.items()}
    def prepare(payload):
        files = []
        for name,data in sorted(members.items()):
            target = safe_relative(payload,name);target.parent.mkdir(parents=True,exist_ok=True)
            write_complete(target,data)
            files.append(dict(path=name,sha256=hashlib.sha256(data).hexdigest(),bytes=len(data)))
        manifest = dict(schema=2,files=files)
        write_complete(payload/'manifest.json',json_bytes(manifest))
        errors = validate_manifest(payload/'manifest.json')
        if errors: raise ForgeError(f'Invalid publication group: {errors}')
        return manifest
    return publish_directory(destination,prepare)


def publish_bundle(source_root, rows, destination, metadata):
    from .core import safe_relative, sha256, validate_manifest, ForgeError
    expected = {}; folded = {}
    for row in rows:
        rel = row['path']
        safe_relative(Path(source_root),rel)
        key=rel.casefold()
        if key in folded: raise ForgeError(f'Duplicate or case-ambiguous bundle member: {rel}')
        if key == 'manifest.json': raise ForgeError('Source cannot replace bundle manifest')
        folded[key]=rel;expected[rel]=dict(row)
    if not expected: raise ForgeError('Cannot publish an empty source bundle')
    def prepare(payload):
        files=[]
        for rel,row in sorted(expected.items(),key=lambda item:Path(item[0])):
            original=safe_relative(Path(source_root),rel)
            target=safe_relative(payload,rel);target.parent.mkdir(parents=True,exist_ok=True)
            checkpoint('before_copy',payload.parent,original)
            # The output is hashed against the pinned plan, never against a
            # second read of a possibly changed original.
            with original.open('rb') as source, target.open('xb') as output:
                while block:=source.read(1024*1024):output.write(block)
                output.flush();os.fsync(output.fileno())
            digest=sha256(target);size=target.stat().st_size
            if digest!=row['sha256'] or ('bytes' in row and size!=row['bytes']):
                raise ForgeError(f'Source snapshot differs from validated plan: {rel}')
            files.append(dict(path=rel,sha256=digest,bytes=size))
            checkpoint('copied',payload.parent,target)
        manifest=dict(metadata,files=files)
        write_complete(payload/'manifest.json',json_bytes(manifest))
        errors=validate_manifest(payload/'manifest.json')
        if errors:raise ForgeError(f'Private bundle invalid: {errors}')
        return manifest
    return publish_directory(destination,prepare)
