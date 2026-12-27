import { useState } from 'react'

const COPY = { zh: ['複製', '已複製'], en: ['Copy', 'Copied'] }

export function Copy({ text, lang }) {
  const [copied, setCopied] = useState(false)
  const copy = () => navigator.clipboard?.writeText(text).then(() => {
    setCopied(true)
    setTimeout(() => setCopied(false), 1500)
  })
  return <button type="button" className="copy" onClick={copy}>{COPY[lang][copied ? 1 : 0]}</button>
}

export const Command = ({ text, lang }) => (
  <div className="command"><pre>{text}</pre><Copy text={text} lang={lang} /></div>
)

export const Tabs = ({ items, value, onChange, label }) => (
  <div className="tabs" role="tablist" aria-label={label}>
    {items.map((x) => (
      <button key={x.id} type="button" role="tab" aria-selected={x.id === value} onClick={() => onChange(x.id)}>{x.label ?? x.title}</button>
    ))}
  </div>
)
