"""Rebuild and verify a shared replay from a checked-out evidence manifest and parts."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path


def native_path(path: Path):
    resolved = str(path.resolve())
    if os.name == 'nt' and not resolved.startswith('\\\\?\\'):
        resolved = ('\\\\?\\UNC\\' + resolved[2:]) if resolved.startswith('\\\\') else ('\\\\?\\' + resolved)
    return Path(resolved)


def reassemble(manifest_path: Path, destination: Path):
    manifest_path, destination = native_path(manifest_path), native_path(destination)
    manifest = json.loads(manifest_path.read_bytes())
    evidence = manifest['evidence']
    if manifest['schema'] != 5 or evidence['schema'] != 1 or evidence['kind'] != 'manifest':
        raise ValueError('Unsupported evidence manifest')
    if evidence['count'] != len(evidence['parts']) or not 1 <= evidence['count'] <= 512:
        raise ValueError('Invalid part count')
    temporary = destination.with_name(destination.name + '.partial')
    digest = hashlib.sha256()
    length = 0
    created = False
    try:
        with temporary.open('xb') as output:
            created = True
            for index, item in enumerate(evidence['parts']):
                expected_name = f"part-{index:05}-{item['sha256']}.json"
                if item['index'] != index or item['file'] != expected_name or len(item['sha256']) != 64 or any(c not in '0123456789abcdef' for c in item['sha256']):
                    raise ValueError('Invalid part path or order')
                part = json.loads((manifest_path.parent / expected_name).read_bytes())
                meta = part['evidence']
                if meta['id'] != evidence['id'] or meta['index'] != index or meta['count'] != evidence['count'] or part['zone'] != manifest['zone']:
                    raise ValueError('Part belongs to a different recording')
                payload = base64.b64decode(part['data'], validate=True)
                if len(payload) != item['bytes'] or hashlib.sha256(payload).hexdigest() != item['sha256']:
                    raise ValueError('Part checksum mismatch')
                output.write(payload)
                digest.update(payload)
                length += len(payload)
        if length != evidence['bytes'] or digest.hexdigest() != evidence['id']:
            raise ValueError('Complete recording checksum mismatch')
        os.replace(temporary, destination)
    except BaseException:
        if created:
            temporary.unlink(missing_ok=True)
        raise
    return length, digest.hexdigest()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('manifest', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    size, digest = reassemble(args.manifest, args.output)
    print(f'Verified {size} bytes, SHA-256 {digest}: {args.output}')
