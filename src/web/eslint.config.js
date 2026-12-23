import js from '@eslint/js'
import globals from 'globals'
import reactHooks from 'eslint-plugin-react-hooks'
import reactRefresh from 'eslint-plugin-react-refresh'
import tseslint from 'typescript-eslint'
import { defineConfig, globalIgnores } from 'eslint/config'

export default defineConfig([
  globalIgnores(['coverage', 'dist', 'playwright-report', 'src/api-types.ts', 'test-results']),
  {
    files: ['**/*.{ts,tsx}'],
    extends: [
      js.configs.recommended,
      tseslint.configs.recommendedTypeChecked, // uses the types, e.g. to find a missing await
      reactHooks.configs.flat.recommended,
      reactRefresh.configs.vite,
    ],
    languageOptions: {
      globals: globals.browser,
      parserOptions: { projectService: true },
    },
    rules: {
      '@typescript-eslint/no-misused-promises': ['error', { checksVoidReturn: { attributes: false } }], // allows async event handlers
      'no-restricted-syntax': [
        'error',
        { selector: "JSXAttribute[name.name='dangerouslySetInnerHTML']", message: 'This can run scripts of an attacker. Use elements instead.' },
      ],
    },
  },
  // a shared file only imports shared files and the ones of the api, never one of an entity or of app; its test may use an entity as an example
  // it covers shared and the folders directly in it (a deeper one needs an entry of its own), but not import()
  ...[['src/shared/*', '\\.\\./'], ['src/shared/*/*', '\\.\\./\\.\\./']].map(([files, out]) => ({
    files: [`${files}.{ts,tsx}`],
    ignores: ['**/*.test.{ts,tsx}'],
    rules: { 'no-restricted-imports': ['error', { patterns: [{ regex: `^${out}(?!api(-rules|-types)?$)`, message: 'A shared file only imports shared files and the ones of the api, see "Folders" in the readme.' }] }] },
  })),
])
