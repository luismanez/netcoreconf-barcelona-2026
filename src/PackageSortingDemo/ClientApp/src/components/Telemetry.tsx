import type { BatchEvent, Metrics } from '../contracts'

const ms = (value: number | null | undefined) => value == null ? '—' : Math.round(value).toString()

export function Scoreboard({ metrics }: { metrics: Metrics | null }) {
  return (
    <section className="scoreboard" aria-label="Live batch metrics">
      <div className="meter">
        <p>Packages classified</p>
        <strong>{metrics?.classified ?? 0}<small> / {metrics?.total ?? 0}</small></strong>
      </div>
      <div className="meter">
        <p>Throughput</p>
        <strong>{metrics?.perSecond == null ? '—' : metrics.perSecond.toFixed(1)}<small> packages/s</small></strong>
      </div>
      <div className="meter">
        <p>HTTP latency <span>p50 / p95</span></p>
        <strong>{ms(metrics?.p50Ms)}<small> / </small>{ms(metrics?.p95Ms)}<small> ms</small></strong>
      </div>
      {metrics && (metrics.intakeErrors > 0 || metrics.processingErrors > 0) &&
        <p className="error-count">{metrics.intakeErrors} intake errors · {metrics.processingErrors} processing errors</p>}
    </section>
  )
}

export function RunLog({ events }: { events: BatchEvent[] }) {
  return (
    <details className="run-log">
      <summary><span aria-hidden="true">›_</span> Run log <small>{events.length} events</small></summary>
      <ol tabIndex={0} aria-label="Batch event history">
        {events.length === 0 && <li>Run a batch to see live events.</li>}
        {events.map((event, index) =>
          <li key={index}><time dateTime={event.at}>{new Date(event.at).toLocaleTimeString()}</time>
            {event.item && <strong>{event.item.packageId}</strong>} <span>{event.message}</span></li>)}
      </ol>
    </details>
  )
}
