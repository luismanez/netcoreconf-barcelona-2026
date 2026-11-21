import { useEffect, useRef, useState } from 'react'
import { changeThreshold, loadDetail } from '../api'
import { routeLabels } from '../contracts'
import type { ItemDetail, ItemSummary, Route } from '../contracts'

interface Props {
  batchId: string
  itemId: string
  preview?: string
  onClose: () => void
  onRoute: (item: ItemSummary) => void
}

const percent = (value: number) => `${(value * 100).toFixed(1)}%`
const duration = (value: number | null) => value === null ? '—' : `${Math.round(value)} ms`

function prettyJson(raw: string) {
  try { return JSON.stringify(JSON.parse(raw), null, 2) }
  catch { return raw }
}

export function PackageDetails({ batchId, itemId, preview, onClose, onRoute }: Props) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [detail, setDetail] = useState<ItemDetail | null>(null)
  const [threshold, setThreshold] = useState(65)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    const element = dialog.current
    element?.showModal()
    return () => element?.close()
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    loadDetail(batchId, itemId, controller.signal)
      .then(result => {
        setDetail(result)
        if (result.threshold !== null) setThreshold(Math.round(result.threshold * 100))
      })
      .catch(cause => {
        if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'Could not load the package.')
      })
    return () => controller.abort()
  }, [batchId, itemId])

  async function applyThreshold() {
    setSaving(true)
    setError('')
    try {
      const next = await changeThreshold(batchId, itemId, threshold / 100)
      setDetail(next)
      onRoute(next.item)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Could not apply the threshold.')
    } finally {
      setSaving(false)
    }
  }

  const probabilities = detail?.decision?.routeProbabilities
  return (
    <dialog ref={dialog} className="detail-drawer" aria-labelledby="detail-title" onCancel={onClose}>
      <header className="drawer-header">
        <h2 id="detail-title">{detail ? `Package ${detail.item.packageId || detail.item.fileName}` : 'Package details'}</h2>
        <button className="button" onClick={onClose} autoFocus>Close</button>
      </header>
      {error && <p role="alert" className="notice">{error}</p>}
      {!detail && !error && <p>Loading package…</p>}
      {detail && <>
        <div className="evidence">
          {preview && <img src={preview} alt={`Warehouse photo for ${detail.item.packageId}`} />}
          {detail.item.note && <div><h3>Operator note</h3><p>{detail.item.note}</p></div>}
        </div>
        {detail.item.error && <p className="notice">{detail.item.error}</p>}
        <dl className="detail-metrics">
          <div><dt>Queue time</dt><dd>{duration(detail.queueMs)}</dd></div>
          <div><dt>Foundry HTTP</dt><dd>{duration(detail.httpMs)}</dd></div>
          {detail.decision && <>
            <div><dt>Visible damage</dt><dd>{percent(detail.decision.visibleDamage)}</dd></div>
            <div><dt>Urgency</dt><dd>{detail.decision.urgency.toFixed(2)} / 3 · {detail.item.urgency}</dd></div>
          </>}
        </dl>
        {detail.decision && detail.item.route && probabilities && <section className="route-detail">
          <h3>Route</h3>
          <p>Proposed <strong>{routeLabels[detail.decision.proposedRoute]}</strong> <span aria-hidden="true">→</span> Applied <strong>{routeLabels[detail.item.route]}</strong></p>
          {detail.item.humanReview && <p className="review-note">Human review · The proposed route probability is below the applied threshold.</p>}
          {(Object.keys(probabilities) as Route[]).map(route => <div className="probability" key={route}>
            <span>{routeLabels[route]}</span>
            <progress max={1} value={probabilities[route]} aria-label={`${routeLabels[route]} probability`} />
            <span>{percent(probabilities[route])}</span>
          </div>)}
          <div className="threshold">
            <label htmlFor="threshold">Review threshold <strong>{threshold}%</strong></label>
            <input id="threshold" type="range" min={0} max={100} value={threshold}
              onChange={event => setThreshold(Number(event.currentTarget.value))} />
            <button className="button button-primary" disabled={saving} onClick={applyThreshold}>
              {saving ? 'Applying…' : 'Apply threshold'}
            </button>
          </div>
        </section>}
        {detail.rawJson && <details className="raw-response">
          <summary>Raw Foundry response</summary><pre>{prettyJson(detail.rawJson)}</pre>
        </details>}
      </>}
    </dialog>
  )
}
