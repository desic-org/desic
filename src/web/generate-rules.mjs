// writes the lengths and patterns of openapi.json to src/api-rules.ts, which api-types.ts can't have; with --check it only says whether that file is up to date
import { readFileSync, writeFileSync } from 'node:fs'

const output = new URL('src/api-rules.ts', import.meta.url)
const { schemas } = JSON.parse(readFileSync(new URL('openapi.json', import.meta.url), 'utf8')).components
const keywords = ['minLength', 'maxLength', 'pattern']

const lines = ['// generated from openapi.json by "npm run generate", don\'t change it yourself', '// a constant per schema, so that only the ones that are used are part of the frontend', '']
for (const [schema, { properties = {} }] of Object.entries(schemas)) {
  const rules = Object.entries(properties)
    .map(([property, value]) => [property, keywords.filter((x) => value[x] !== undefined).map((x) => `${x}: ${JSON.stringify(value[x])}`)])
    .filter(([, values]) => values.length > 0)
  if (rules.length > 0) lines.push(`export const ${schema} = {`, ...rules.map(([property, values]) => `  ${property}: { ${values.join(', ')} },`), '}', '')
}
const text = lines.join('\n')

if (!process.argv.includes('--check')) writeFileSync(output, text)
else if (readFileSync(output, 'utf8').replaceAll('\r\n', '\n') !== text) {
  console.error('src/api-rules.ts is outdated, run "npm run generate"')
  process.exitCode = 1
}
