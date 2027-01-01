import assert from 'node:assert/strict';
import test from 'node:test';
import {
  markIssuesSolved,
  parseIssueIds,
} from '../scripts/issue-priorities.ts';

const priorities = [
  '1. #38 - VR legs',
  '   https://github.com/wiibloke/TurboVerseVR/issues/38',
  '2. #35 - Incoming damage',
  '   #13 - Repairs',
  '   https://github.com/wiibloke/TurboVerseVR/issues/13',
  '3. #30 - Veering',
  '',
].join('\n');

test('parses comma-separated issue numbers and deduplicates them', () => {
  assert.deepEqual(parseIssueIds('38, #30,38'), [38, 30]);
  assert.throws(() => parseIssueIds('38,,30'), /Invalid issue number/);
  assert.throws(() => parseIssueIds('0'), /Invalid issue number/);
  assert.throws(() => parseIssueIds('abc'), /Invalid issue number/);
});

test('marks only requested issue headings, including grouped issues', () => {
  const marked = markIssuesSolved(priorities, [13, 30]);
  assert.match(marked, /^1\. #38 - VR legs$/m);
  assert.match(marked, /^2\. #35 - Incoming damage$/m);
  assert.match(marked, /^ {3}#13 - Repairs \[SOLVED\]$/m);
  assert.match(marked, /^3\. #30 - Veering \[SOLVED\]$/m);
  assert.match(marked, /issues\/13$/m);
  assert.equal(markIssuesSolved(marked, [13, 30]), marked);
});

test('rejects an unknown issue without returning a partial result', () => {
  assert.throws(() => markIssuesSolved(priorities, [38, 99]), /99/);
  assert.throws(
    () => markIssuesSolved(priorities, []),
    /positive issue number/,
  );
});

test('preserves CRLF and does not match issue URLs as headings', () => {
  const text =
    '1. #38 - VR legs\r\n   https://github.com/wiibloke/TurboVerseVR/issues/99\r\n';
  assert.equal(
    markIssuesSolved(text, [38]),
    '1. #38 - VR legs [SOLVED]\r\n   https://github.com/wiibloke/TurboVerseVR/issues/99\r\n',
  );
  assert.throws(() => markIssuesSolved(text, [99]), /99/);
});
