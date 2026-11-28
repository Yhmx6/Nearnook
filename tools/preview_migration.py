"""Read-only legacy archive audit. Reports contain no conversation text or credentials."""
import argparse, hashlib, json
from pathlib import Path

def preview(path):
    path = Path(path).resolve()
    before = path.read_bytes()
    rows = json.loads(before.decode('utf-8-sig'))
    if not isinstance(rows, list) or any(not isinstance(r, dict) or not isinstance(r.get('Text'), str) for r in rows):
        raise ValueError('Invalid conversation archive')
    ids = [r.get('MessageId') for r in rows if r.get('MessageId')]
    if len(ids) != len(set(ids)):
        raise ValueError('Duplicate message IDs')
    photos = [p for r in rows for p in r.get('PhotoPreviews') or []]
    digest = hashlib.sha256(before).hexdigest()
    return dict(path=str(path), sha256=digest, rows=len(rows), existing_ids=len(ids),
                ids_to_assign=len(rows)-len(ids), preferences=sum(bool(r.get('PreferenceValue')) for r in rows),
                memories=sum(r.get('MemoryTier') in ('recent','long','permanent') for r in rows),
                photo_references=len(photos), legacy_replies_without_provenance=sum(not r.get('Mine') and r.get('ContextSources') is None for r in rows),
                source_unchanged=before == path.read_bytes(), mode='read-only')

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('archives', nargs='+')
    parser.add_argument('--report', required=True)
    args = parser.parse_args()
    destination = Path(args.report).resolve()
    if destination in [Path(p).resolve() for p in args.archives]:
        raise ValueError('Report must not replace an archive')
    result = [preview(p) for p in args.archives]
    destination.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps(result,ensure_ascii=False,indent=2))
