import type { ItemDetail, StagedBatch } from './contracts'

async function ensureSuccess(response: Response): Promise<Response> {
  if (response.ok) return response
  const body = await response.json().catch(() => null) as { error?: string } | null
  throw new Error(body?.error ?? (response.status === 413
    ? 'The full batch is too large. Choose a smaller group of photos.'
    : `The app returned HTTP ${response.status}.`))
}

async function post(path: string, body?: FormData | object) {
  const tokenResponse = await ensureSuccess(await fetch('/api/antiforgery'))
  const { token } = await tokenResponse.json() as { token: string }
  const headers = new Headers({ 'X-CSRF-TOKEN': token })
  if (body && !(body instanceof FormData)) headers.set('Content-Type', 'application/json')
  return ensureSuccess(await fetch(path, {
    method: 'POST',
    headers,
    body: body instanceof FormData ? body : body ? JSON.stringify(body) : undefined,
  }))
}

export async function stageBatch(files: File[]): Promise<StagedBatch> {
  const form = new FormData()
  for (const file of files) form.append('files', file)
  return (await post('/api/batches', form)).json() as Promise<StagedBatch>
}

export async function startBatch(batchId: string) {
  await post(`/api/batches/${batchId}/start`)
}

export async function loadDetail(batchId: string, itemId: string, signal: AbortSignal): Promise<ItemDetail> {
  return (await ensureSuccess(await fetch(`/api/batches/${batchId}/items/${itemId}`, { signal }))).json() as Promise<ItemDetail>
}

export async function changeThreshold(batchId: string, itemId: string, threshold: number): Promise<ItemDetail> {
  return (await post(`/api/batches/${batchId}/items/${itemId}/threshold`, { threshold })).json() as Promise<ItemDetail>
}
