"""The card drift file (facts/drift/<meta>.json) is well formed and agrees with the card file's overlay header.

It lists base rows that differ from the 37.0 client export (allowlist) or are built from it (clientRows). CI has no client export,
so this checks only what the two files say about each other; the comparison with the export is private tooling
(tools/card_drift.py). Run through tests/run.py (suite facts-drift). Schema: facts/README.md.
"""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
META = 'violet-hold-2026-09'
CLASSES = {'rework', 'script', 'balance-held', 'tags-held', 'text-layout', 'export-quirk', 'absent'}
FIELD = re.compile(r'^(absent|dbf|name|text|tag:\d+|ref:\d+)$')


def field_key(field):
    kind, _, number = field.partition(':')
    return ('absent', 'dbf', 'name', 'text', 'tag', 'ref').index(kind), int(number) if number else 0


class DriftFileTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.facts = json.loads((ROOT / 'facts' / (META + '.json')).read_text(encoding='utf-8'))
        cls.drift = json.loads((ROOT / 'facts' / 'drift' / (META + '.json')).read_text(encoding='utf-8'))
        cls.non_snapshot_overlay_ids = {row['id'] for row in cls.facts['overlay']['cards'] if not row.get('snapshot', False)}
        cls.base_ids = {row['id'] for row in cls.facts['cards']} - cls.non_snapshot_overlay_ids

    def test_header_matches_the_card_file(self):
        overlay = self.facts['overlay']
        self.assertEqual(self.drift['schemaVersion'], 1)
        self.assertEqual(self.drift['meta'], self.facts['meta'])
        self.assertEqual(self.drift['clientBuild'], overlay['sourceBuild'])
        self.assertEqual(self.drift['exportSha256'], overlay['exportSha256'])
        self.assertEqual(set(self.drift), {'schemaVersion', 'meta', 'clientBuild', 'exportSha256', 'clientRows', 'allowlist'})

    def test_client_rows(self):
        rows = self.drift['clientRows']
        self.assertEqual(rows, sorted(set(rows)), 'sorted and unique')
        self.assertFalse(set(rows) - self.base_ids, 'every client row is a base row of the card file')
        self.assertFalse(set(rows) & self.non_snapshot_overlay_ids, 'no client row is a non-snapshot overlay id')

    def test_allowlist(self):
        entries = self.drift['allowlist']
        ids = [entry['id'] for entry in entries]
        self.assertEqual(ids, sorted(set(ids)), 'sorted by id, unique')
        self.assertFalse(set(ids) - self.base_ids, 'every allowlisted id is a base row of the card file')
        self.assertFalse(set(ids) & self.non_snapshot_overlay_ids, 'no allowlisted id is a non-snapshot overlay id')
        self.assertFalse(set(ids) & set(self.drift['clientRows']), 'no id is both a client row and allowlisted')
        for entry in entries:
            self.assertEqual(set(entry), {'id', 'class', 'fields', 'reason'}, entry['id'])
            self.assertIn(entry['class'], CLASSES, entry['id'])
            self.assertTrue(isinstance(entry['reason'], str) and entry['reason'].strip(), entry['id'] + ': reason')
            fields = entry['fields']
            self.assertTrue(fields and all(isinstance(f, str) and FIELD.match(f) for f in fields), entry['id'] + ': fields')
            self.assertEqual(fields, sorted(set(fields), key=field_key), entry['id'] + ': fields sorted and unique')
            self.assertEqual('absent' in fields, fields == ['absent'], entry['id'] + ': absent stands alone')
            self.assertEqual(entry['class'] == 'absent', fields == ['absent'], entry['id'] + ': class absent iff field absent')

    def test_client_rows_not_missing_in_locales(self):
        collectible_with_text = {
            row['id']
            for rows in (self.facts['cards'], self.facts['overlay']['cards'])
            for row in rows
            if dict(row.get('tags', [])).get(321) == 1 and row.get('text', '').strip()
        }
        client_rows = set(self.drift['clientRows']) & collectible_with_text
        offenders = {}
        for path in sorted((ROOT / 'facts').glob(META + '.*.json')):
            locale = json.loads(path.read_text(encoding='utf-8'))
            missing = client_rows & set(locale.get('missing', []))
            if missing:
                offenders[path.name] = sorted(missing)
        self.assertFalse(offenders, 'collectible client rows marked missing in locale files: %r' % offenders)

    def test_core_reprints_match_base_gameplay_tags(self):
        # Distinct cards sharing a CORE_ suffix and known rework held out for its own PR.
        distinct_cards = {'EDR_001'}  # Hopeful Dryad vs CORE_EDR_001 Babbling Bookcase
        rework_allowlist = {'EX1_323'}  # Lord Jaraxxus minion -> hero rework
        gameplay_tags = {
            45, 47, 48, 187, 189, 190, 191, 192, 194, 197, 199, 200, 202, 215, 217,
            218, 219, 220, 292, 363, 380, 443, 685, 791, 1085, 1211, 1333, 1635, 1720,
        }

        def norm_tags(row):
            tags = {k: v for k, v in row.get('tags', []) if v != 0}
            if tags.get(202) == 7 and 45 in tags and 187 not in tags:
                tags[187] = tags.pop(45)
            if tags.get(311) or tags.get(332):
                tags[1211] = 1
                tags.pop(311, None)
                tags.pop(332, None)
            return {k: tags[k] for k in gameplay_tags if k in tags}

        def norm_text(value):
            value = re.sub(r'~GAMEPLAY_ASPROXY_[A-Za-z0-9_]+', '', value or '')
            value = value.replace('<b>', '').replace('</b>', '')
            value = value.replace('&', '').replace('\xa0', ' ').replace('_', ' ')
            return re.sub(r'\s+', ' ', value).strip()

        by_id = {row['id']: row for row in self.facts['cards']}
        for row in self.facts['overlay']['cards']:
            if not row.get('snapshot', False):
                by_id[row['id']] = row

        mismatches = {}
        for card_id, core_row in sorted(by_id.items()):
            if not card_id.startswith('CORE_'):
                continue
            base_id = card_id[5:]
            if base_id.startswith('VAN_') or base_id in distinct_cards or base_id in rework_allowlist:
                continue
            base_row = by_id.get(base_id)
            if base_row is None:
                continue
            base_tags, core_tags = norm_tags(base_row), norm_tags(core_row)
            tag_diffs = {k: (base_tags.get(k), core_tags.get(k)) for k in sorted(gameplay_tags) if base_tags.get(k) != core_tags.get(k)}
            base_text, core_text = norm_text(base_row.get('text')), norm_text(core_row.get('text'))
            if tag_diffs or base_text != core_text:
                mismatches[base_id] = {'tags': tag_diffs, 'base_text': base_text, 'core_text': core_text}

        self.assertFalse(mismatches, 'CORE_<base> parity mismatches: %r' % mismatches)


if __name__ == '__main__':
    unittest.main()
