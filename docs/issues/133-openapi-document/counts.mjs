// Counts what a reader finds in a document of the API: node counts.mjs <before.json> <after.json>
import { readFileSync } from 'node:fs';

const DEFAULTS = ['OK', 'Created', 'Bad Request', 'Not Found', 'Conflict', 'Content Too Large'];

function count(file) {
  const document = JSON.parse(readFileSync(file, 'utf8'));
  const operations = Object.values(document.paths).flatMap(path => Object.values(path));
  const bodies = operations.map(o => o.requestBody).filter(Boolean);
  const json = bodies.map(b => b.content['application/json']).filter(Boolean);
  const forms = bodies.map(b => b.content['multipart/form-data']?.schema).filter(Boolean);
  const responses = operations.flatMap(o => Object.entries(o.responses));
  const isSuccess = ([status]) => status.startsWith('2');
  const schemas = Object.values(document.components.schemas);
  const fields = [...schemas, ...forms].flatMap(s => Object.values(s.properties ?? {}));
  const of = (list, test) => `${list.filter(test).length} of ${list.length}`;

  return {
    'Operations with a summary and a description': of(operations, o => o.summary && o.description),
    'Parameters with a description': of(operations.flatMap(o => o.parameters ?? []), p => p.description),
    'Schemas with a description': of(schemas, s => s.description),
    'Fields with a description': of(fields, f => f.description),
    'Fields marked as required': `${[...schemas, ...forms].flatMap(s => s.required ?? []).length}`,
    'Bodies marked as required': of(bodies, b => b.required),
    'JSON requests with an example': of(json, b => b.example),
    'Successes with a schema': of(responses.filter(isSuccess), ([, r]) => r.content),
    'Refusals with a schema': of(responses.filter(r => !isSuccess(r)), ([, r]) => r.content),
    'Answers with a description of their own': of(responses, ([, r]) => !DEFAULTS.includes(r.description)),
  };
}

const [before, after] = process.argv.slice(2).map(count);
console.log('| | Before | After |\n|---|---|---|');
for (const name of Object.keys(before)) console.log(`| ${name} | ${before[name]} | ${after[name]} |`);
