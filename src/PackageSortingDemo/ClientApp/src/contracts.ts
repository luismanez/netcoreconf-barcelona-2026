export type Route = 'continue' | 'repack' | 'inspect'
export type Urgency = 'Low' | 'Normal' | 'High' | 'Critical'

export interface ItemSummary {
  id: string
  fileIndex: number
  fileName: string
  packageId: string
  note: string | null
  status: 'queued' | 'scanning' | 'sorted' | 'failed'
  route: Route | null
  humanReview: boolean
  urgency: Urgency | null
  error: string | null
}

export interface Metrics {
  total: number
  classified: number
  intakeErrors: number
  processingErrors: number
  perSecond: number | null
  p50Ms: number | null
  p95Ms: number | null
}

export interface StagedBatch {
  id: string
  items: ItemSummary[]
  metrics: Metrics
}

export interface BatchEvent {
  kind: 'ready' | 'started' | 'item' | 'log' | 'finished'
  at: string
  message: string
  item: ItemSummary | null
  metrics: Metrics | null
}

export interface ItemDetail {
  item: ItemSummary
  decision: {
    visibleDamage: number
    proposedRoute: Route
    routeProbabilities: Record<Route, number>
    urgency: number
  } | null
  rawJson: string | null
  queueMs: number | null
  httpMs: number | null
  threshold: number | null
}

export const routeLabels: Record<Route, string> = {
  continue: 'Continue',
  repack: 'Repack',
  inspect: 'Inspect',
}
