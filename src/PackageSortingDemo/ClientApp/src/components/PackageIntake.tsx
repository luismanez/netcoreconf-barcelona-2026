import { useRef, useState } from 'react'

interface Props {
  busy: boolean
  canStart: boolean
  onFiles: (files: File[]) => void
  onStart: () => void
}

export function PackageIntake({ busy, canStart, onFiles, onStart }: Props) {
  const input = useRef<HTMLInputElement>(null)
  const [dragging, setDragging] = useState(false)
  return (
    <section aria-label="Package intake" className={`intake ${dragging ? 'dragging' : ''}`}
      onDragOver={event => { event.preventDefault(); if (!busy) setDragging(true) }}
      onDragLeave={event => {
        if (!event.currentTarget.contains(event.relatedTarget as Node | null)) setDragging(false)
      }}
      onDrop={event => {
        event.preventDefault()
        setDragging(false)
        if (!busy) onFiles(Array.from(event.dataTransfer.files))
      }}>
      <span className="upload-mark" aria-hidden="true">↑</span>
      <div className="intake-copy">
        <strong>Drop package photos</strong>
        <span>PNG or JPEG · Up to 60 files</span>
      </div>
      <input ref={input} type="file" aria-label="Choose package photos" accept="image/png,image/jpeg" multiple hidden
        onChange={event => {
          onFiles(Array.from(event.currentTarget.files ?? []))
          event.currentTarget.value = ''
        }} />
      <button className="button" onClick={() => input.current?.click()} disabled={busy}>Choose photos</button>
      <button className="button button-primary" onClick={onStart} disabled={!canStart}>Start sorting <span aria-hidden="true">→</span></button>
    </section>
  )
}
