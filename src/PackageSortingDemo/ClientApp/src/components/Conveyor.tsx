import { useLayoutEffect, useRef } from 'react'
import { routeLabels } from '../contracts'
import type { ItemSummary, Route } from '../contracts'

interface Props {
  items: ItemSummary[]
  previews: Record<string, string>
  onSelect: (item: ItemSummary) => void
}

const routes: Route[] = ['continue', 'repack', 'inspect']

function animateParcel(node: HTMLElement, source: DOMRect, target: DOMRect) {
  const moving = node.cloneNode(true) as HTMLButtonElement
  moving.setAttribute('aria-hidden', 'true')
  moving.disabled = true
  Object.assign(moving.style, {
    position: 'fixed', left: `${target.left}px`, top: `${target.top}px`,
    width: `${target.width}px`, height: `${target.height}px`, zIndex: '4', pointerEvents: 'none',
  })
  document.body.append(moving)
  moving.animate([
    { transform: `translate(${source.left - target.left}px, ${source.top - target.top}px) scale(.9)`, opacity: .8 },
    { transform: 'none', opacity: 1 },
  ], { duration: 460, easing: 'cubic-bezier(.16,.8,.28,1)' }).finished
    .then(() => moving.remove(), () => moving.remove())
}

export function Conveyor({ items, previews, onSelect }: Props) {
  const root = useRef<HTMLElement>(null)
  const positions = useRef(new Map<string, { rect: DOMRect; destination?: string }>())
  const queue = items.filter(item => item.status === 'queued')
  const scanning = items.filter(item => item.status === 'scanning')
  const failures = items.filter(item => item.status === 'failed')

  useLayoutEffect(() => {
    const next = new Map<string, { rect: DOMRect; destination?: string }>()
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    for (const node of root.current?.querySelectorAll<HTMLElement>('[data-item]') ?? []) {
      const key = node.dataset.item!
      const rect = node.getBoundingClientRect()
      const destination = node.dataset.destination
      next.set(key, { rect, destination })
      const previous = positions.current.get(key)
      if (previous && destination && destination !== previous.destination && !reduceMotion)
        animateParcel(node, previous.rect, rect)
    }
    positions.current = next
  }, [items])

  function card(item: ItemSummary) {
    return (
      <button key={item.id} className={`parcel parcel--${item.status}`} type="button"
        data-item={item.id} data-destination={item.status === 'sorted' ? item.route : undefined}
        onClick={() => onSelect(item)} disabled={item.status === 'queued' || item.status === 'scanning'}
        aria-label={`Package ${item.packageId || item.fileName}${item.urgency ? `, ${item.urgency} urgency` : ''}${item.humanReview ? ', human review' : ''}`}>
        {previews[item.id] ? <img src={previews[item.id]} alt="" /> : <span className="parcel-placeholder" aria-hidden="true">!</span>}
        <span className="parcel-id">{item.packageId || item.fileName}</span>
        {item.urgency && <span className={`urgency urgency--${item.urgency.toLowerCase()}`}>{item.urgency}</span>}
        {item.humanReview && <span className="review-tag">Human review</span>}
        {item.error && <span className="parcel-error" title={item.error}>{item.error}</span>}
      </button>
    )
  }

  return (
    <section ref={root} className="conveyor" aria-labelledby="conveyor-title">
      <div className="section-bar">
        <h2 id="conveyor-title"><i aria-hidden="true" /> Sorting line</h2>
        <span>{queue.length} waiting <b aria-hidden="true">·</b> {scanning.length} in flight</span>
      </div>
      <div className="line-grid">
        <section className="lane infeed" aria-label="Incoming packages">
          <div className="lane-heading"><h3>Incoming</h3><span>{queue.length}</span></div>
          <div className="belt">
            {queue.length === 0
              ? <p className="lane-empty">{items.length ? 'Queue clear' : 'Load photos to fill the queue'}</p>
              : <div className="parcel-grid">{queue.slice(0, 8).map(card)}</div>}
            {queue.length > 8 && <p className="more">+{queue.length - 8} in queue</p>}
          </div>
        </section>
        <section className={`lane scanner ${scanning.length ? 'scanner--active' : ''}`} aria-label="Scanner">
          <div className="lane-heading"><h3>Scanner</h3><span>{scanning.length}</span></div>
          <div className="scanner-gate">
            <div className="scanner-beam" aria-hidden="true" />
            {scanning.length
              ? <div className="parcel-grid">{scanning.map(card)}</div>
              : <p className="lane-empty">Scanner idle</p>}
          </div>
        </section>
        <section className="destinations" aria-label="Destinations">
          {routes.map(route => {
            const sorted = items.filter(item => item.route === route).reverse()
            return (
              <section key={route} className={`lane destination destination--${route}`}>
                <div className="lane-heading"><h3>{routeLabels[route]}</h3><span>{sorted.length}</span></div>
                {sorted.length
                  ? <div className="parcel-grid destination-packages">{sorted.map(card)}</div>
                  : <p className="lane-empty" aria-label="No packages in this lane">—</p>}
              </section>
            )
          })}
        </section>
      </div>
      {failures.length > 0 && <section className="failed-lane" aria-label="Package errors">
        <div className="lane-heading"><h3>Package errors</h3><span>{failures.length}</span></div>
        <div className="parcel-grid">{failures.map(card)}</div>
      </section>}
    </section>
  )
}
