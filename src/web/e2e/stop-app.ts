import { readFileSync } from 'node:fs'
import { setTimeout as delay } from 'node:timers/promises'
import { processIdFile } from './run.ts'

// playwright ends all processes at once, so aspire couldn't remove its containers anymore; this only stops the AppHost, which makes aspire do that
export default async function stopApp() {
  const processId = Number(readFileSync(processIdFile, 'utf8'))
  try {
    process.kill(processId)
    for (let i = 0; i < 60; i++) {
      await delay(500)
      process.kill(processId, 0) // only checks if it's still running, throws if not
    }
  } catch (error) {
    if ((error as NodeJS.ErrnoException).code !== 'ESRCH') throw error
  }
}
