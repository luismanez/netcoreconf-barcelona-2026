import { useEffect, useRef, useState } from 'react'
import { stageBatch, startBatch } from './api'
import type { BatchEvent, ItemSummary, Metrics, StagedBatch } from './contracts'
import { PackageIntake } from './components/PackageIntake'
import { Conveyor } from './components/Conveyor'
import { PackageDetails } from './components/PackageDetails'
import { Scoreboard, RunLog } from './components/Telemetry'

type Phase = 'idle' | 'loading' | 'staged' | 'connecting' | 'running' | 'finished' | 'interrupted'
const phaseLabels: Record<Phase, string> = {
  idle: 'Awaiting photos', loading: 'Loading photos', staged: 'Batch staged',
  connecting: 'Connecting', running: 'Sorting live', finished: 'Run complete', interrupted: 'Run interrupted',
}

export function App() {
  const [phase, setPhase] = useState<Phase>('idle')
  const [batch, setBatch] = useState<StagedBatch | null>(null)
  const [items, setItems] = useState<Record<string, ItemSummary>>({})
  const [previews, setPreviews] = useState<Record<string, string>>({})
  const [metrics, setMetrics] = useState<Metrics | null>(null)
  const [log, setLog] = useState<BatchEvent[]>([])
  const [selected, setSelected] = useState<ItemSummary | null>(null)
  const [error, setError] = useState('')
  const stream = useRef<EventSource | null>(null)
  const locked = phase === 'loading' || phase === 'connecting' || phase === 'running'

  useEffect(() => () => {
    for (const url of Object.values(previews)) URL.revokeObjectURL(url)
  }, [previews])

  useEffect(() => () => stream.current?.close(), [])

  async function stage(files: File[]) {
    if (locked || files.length === 0) return
    if (files.length > 60) {
      setError('Choose between 1 and 60 photos.')
      return
    }
    setError('')
    setPhase('loading')
    try {
      const next = await stageBatch(files)
      setBatch(next)
      setItems(Object.fromEntries(next.items.map(item => [item.id, item])))
      setPreviews(Object.fromEntries(next.items.flatMap(item => item.error
        ? [] : [[item.id, URL.createObjectURL(files[item.fileIndex])]])))
      setMetrics(next.metrics)
      setLog([])
      setSelected(null)
      setPhase('staged')
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The photos could not be loaded.')
      setPhase(phase)
    }
  }

  function updateItem(item: ItemSummary) {
    setItems(previous => {
      if (!previous[item.id]) return previous
      const next = { ...previous }
      delete next[item.id]
      next[item.id] = item
      return next
    })
  }

  function start() {
    if (!batch || phase !== 'staged' || stream.current) return
    setError('')
    setPhase('connecting')
    const batchId = batch.id
    const events = new EventSource(`/api/batches/${batchId}/events`)
    stream.current = events

    function close() {
      events.close()
      stream.current = null
    }

    events.onmessage = async message => {
      const event = JSON.parse(message.data) as BatchEvent
      if (event.kind === 'ready') {
        try {
          await startBatch(batchId)
        } catch (cause) {
          close()
          setError(cause instanceof Error ? cause.message : 'The batch could not be started.')
          setPhase('interrupted')
        }
        return
      }
      if (event.kind === 'started') setPhase('running')
      if (event.item && event.kind === 'item') updateItem(event.item)
      if (event.metrics) setMetrics(event.metrics)
      setLog(previous => [...previous, event])
      if (event.kind === 'finished') {
        close()
        setPhase('finished')
      }
    }
    events.onerror = () => {
      close()
      setPhase('interrupted')
      setError('The live connection ended. Wait for active calls to finish before loading another batch.')
    }
  }

  const packages = Object.values(items)
  return (
    <main className="app">
      <header className="topbar">
        <div className="title-wrap">
          <span className="brand-mark" aria-hidden="true"><i /><i /><i /></span>
          <div><h1>Package sorting</h1><p>Microsoft Foundry <span aria-hidden="true">/</span> Microsoft-Decision-1.1</p></div>
        </div>
        <div className={`phase phase--${phase}`}><span aria-hidden="true" />{phaseLabels[phase]}</div>
      </header>
      <Scoreboard metrics={metrics} />
      <PackageIntake busy={locked} canStart={phase === 'staged' && packages.some(item => item.status === 'queued')}
        onFiles={stage} onStart={start} />
      {error && <p className="notice" role="alert">{error}</p>}
      <Conveyor items={packages} previews={previews} onSelect={setSelected} />
      <RunLog events={log} />
      {batch && selected && <PackageDetails key={selected.id} batchId={batch.id} itemId={selected.id}
        preview={previews[selected.id]} onClose={() => setSelected(null)} onRoute={updateItem} />}
    </main>
  )
}
