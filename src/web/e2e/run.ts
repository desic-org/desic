import { randomInt } from 'node:crypto'
import { rmSync } from 'node:fs'
import { createServer } from 'node:net'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

// each run has its own ports and files, so that several checkouts can run the tests at the same time, also next to an AppHost
// the first process chooses the ports, and the processes that it starts get the same ones
const isFirstProcess = !process.env.E2E_PORTS
process.env.E2E_PORTS ??= (await chooseFreePorts(5)).join(',')

export const [bffPort, keycloakPort, dashboardPort, dashboardOtlpPort, dashboardResourceServicePort] = process.env.E2E_PORTS.split(',').map(Number)
export const databaseFileName = `desic-e2e-${bffPort}.db` // in the temp folder
export const processIdFile = join(tmpdir(), `desic-e2e-${bffPort}.pid`) // of the AppHost

// not in stop-app.ts, because playwright doesn't use that when the application didn't start
if (isFirstProcess) process.on('exit', deleteFiles)

function deleteFiles() {
  const databaseFile = join(tmpdir(), databaseFileName)
  for (const file of [databaseFile, `${databaseFile}-shm`, `${databaseFile}-wal`, processIdFile]) {
    // tries again for up to 40 seconds, because the api may still be stopping (recursive is necessary for that)
    rmSync(file, { force: true, maxRetries: 20, recursive: true, retryDelay: 200 })
  }
}

async function chooseFreePorts(count: number): Promise<number[]> {
  const ports = new Set<number>()
  while (ports.size < count) {
    // not the ones that the operating system gives to outgoing connections (from 32768 on linux, and 49152 on windows and mac), because the ports are only used after the frontend is built
    const port = randomInt(20_000, 32_768)
    if ((await isFree(port, '127.0.0.1')) && (await isFree(port, '::1'))) ports.add(port) // the application uses both addresses of localhost
  }
  return [...ports]
}

function isFree(port: number, address: string): Promise<boolean> {
  return new Promise((resolve) => {
    const server = createServer()
    server.once('error', (error: NodeJS.ErrnoException) => resolve(error.code === 'EADDRNOTAVAIL' || error.code === 'EAFNOSUPPORT')) // a computer without ipv6
    server.listen(port, address, () => server.close(() => resolve(true)))
  })
}
