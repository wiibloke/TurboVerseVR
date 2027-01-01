import { readFile, writeFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import process from 'node:process';
import { pathToFileURL } from 'node:url';

const solvedMarker = ' [SOLVED]';

export function parseIssueIds(value: string): number[] {
  const ids = value.split(',').map((part) => {
    const match = /^#?(\d+)$/.exec(part.trim());
    if (
      !match ||
      !Number.isSafeInteger(Number(match[1])) ||
      Number(match[1]) < 1
    ) {
      throw new Error(`Invalid issue number: "${part.trim()}"`);
    }
    return Number(match[1]);
  });
  return [...new Set(ids)];
}

export function markIssuesSolved(text: string, ids: readonly number[]): string {
  if (!ids.length || ids.some((id) => !Number.isSafeInteger(id) || id < 1)) {
    throw new Error('At least one positive issue number is required');
  }
  const requested = new Set(ids);
  const found = new Set<number>();
  const lines = text.split('\n').map((line) => {
    const match = /^[ \t]*(?:\d+\.[ \t]+)?#(\d+)[ \t]+-/.exec(line);
    if (!match) return line;
    const id = Number(match[1]);
    found.add(id);
    if (!requested.has(id)) return line;
    const ending = line.endsWith('\r') ? '\r' : '';
    const body = ending ? line.slice(0, -1) : line;
    return (body.endsWith(solvedMarker) ? body : body + solvedMarker) + ending;
  });
  const missing = [...requested].filter((id) => !found.has(id));
  if (missing.length) {
    throw new Error(
      `Issue(s) not found in the priorities file: ${missing.join(', ')}`,
    );
  }
  return lines.join('\n');
}

async function main() {
  const [rawIds, ...paths] = process.argv.slice(2);
  if (!rawIds || !paths.length) {
    throw new Error('Usage: issue-priorities.ts <id[,id...]> <file> [file...]');
  }
  const ids = parseIssueIds(rawIds);
  const updates = await Promise.all(
    paths.map(async (path) => {
      const contents = await readFile(path, 'utf8');
      return { path, contents, updated: markIssuesSolved(contents, ids) };
    }),
  );
  for (const { path, contents, updated } of updates) {
    if (contents !== updated) await writeFile(path, updated, 'utf8');
  }
}

if (
  process.argv[1] &&
  import.meta.url === pathToFileURL(resolve(process.argv[1])).href
) {
  main().catch((error: unknown) => {
    console.error(error instanceof Error ? error.message : error);
    process.exitCode = 1;
  });
}
