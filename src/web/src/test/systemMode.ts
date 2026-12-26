import { act } from '@testing-library/react'
import { http, HttpResponse, type HttpHandler, type HttpResponseInit, type JsonBodyType } from 'msw'
import { getApi, getUrl, problemTypes, type SystemStatus } from '../api'
import { server } from './server'

// the status of the api of the test; change it to switch, which the site notices with its next request, or with askApi
export let status: SystemStatus

// an answer with the mode of that moment, as every answer of the api has
export const answer = (body: JsonBodyType, init?: HttpResponseInit) => HttpResponse.json(body, { ...init, headers: { 'System-Mode': status.mode, ...init?.headers } })
export const noContent = () => new HttpResponse(null, { headers: { 'System-Mode': status.mode }, status: 204 })

// what the api refuses in the mode of that moment; undefined when it doesn't
function refuse(request: Request) {
  const { pathname } = new URL(request.url)
  if (pathname === '/api/v1/system-status') return undefined
  if (status.mode === 'Down') return answer({ detail: status.message, status: 503, title: 'The system is down for maintenance.', type: problemTypes.down }, { status: 503 })
  if (status.mode === 'Normal' || request.method === 'GET' || pathname.startsWith('/api/v1/me/preferences')) return undefined
  return answer({ detail: status.message, status: 403, title: 'The system is read-only.', type: problemTypes.readOnly }, { status: 403 })
}

// an api with a mode, which is normal at the start, also for the site; the handlers only get what it doesn't refuse
export async function startSystem(...handlers: HttpHandler[]) {
  status = { canChange: true, minimumMode: 'Normal', mode: 'Normal' }
  server.use(
    http.all('/api/*', ({ request }) => refuse(request)),
    http.get('/api/v1/system-status', () => answer(status)),
    http.put('/api/v1/system-status', async ({ request }) => {
      Object.assign(status, await request.json())
      return answer(status)
    }),
    ...handlers,
  )
  await askApi()
}

// any request, with which the site notices the mode
export const askApi = () => act(async () => void (await getApi(getUrl('/v1/system-status'))))
