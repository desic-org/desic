import { execFileSync, spawn } from 'node:child_process'
import { readFileSync, writeFileSync } from 'node:fs'
import { bffPort, dashboardOtlpPort, dashboardPort, dashboardResourceServicePort, databaseFileName, keycloakPort, processIdFile } from './run.ts'

// starts the complete application with the AppHost, using the built frontend (as when deployed) and a new database
// not with dotnet run, because ending that on windows also ends the aspire process that removes the containers (see stop-app.ts)
const directory = '../AppHost'
const assembly = execFileSync('dotnet', ['build', directory, '-t:Build', '-getProperty:TargetPath'], { encoding: 'utf8' }).trim()
const launchSettings = JSON.parse(readFileSync(`${directory}/Properties/launchSettings.json`, 'utf8')) as {
  profiles: { https: { environmentVariables: Record<string, string> } }
}
const { environmentVariables } = launchSettings.profiles.https

const appHost = spawn('dotnet', [assembly], {
  cwd: directory,
  env: {
    ...process.env,
    ...environmentVariables,
    ASPIRE_DASHBOARD_OTLP_ENDPOINT_URL: `https://localhost:${dashboardOtlpPort}`,
    ASPIRE_RESOURCE_SERVICE_ENDPOINT_URL: `https://localhost:${dashboardResourceServicePort}`,
    ASPNETCORE_URLS: `https://localhost:${dashboardPort}`,
    Bff__Port: String(bffPort),
    DbProvider: 'Sqlite',
    Frontend__UseBuiltFiles: 'true',
    Keycloak__Port: String(keycloakPort),
    'Parameters__keycloak-password': process.env.E2E_PASSWORD,
    'Parameters__keycloak-users-password': process.env.E2E_PASSWORD,
    Sqlite__DatabaseFileName: databaseFileName,
  },
  stdio: 'inherit',
})
writeFileSync(processIdFile, String(appHost.pid))
appHost.on('exit', (code) => process.exit(code ?? 1))
