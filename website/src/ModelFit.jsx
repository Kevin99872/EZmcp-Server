import { useState } from 'react'

// Same list and rule as ModelAdvisor in Models.cs: size + 20% must fit in 90% of the card's memory.
const MODELS = [
  ['qwen2.5:0.5b', 0.4], ['qwen2.5:1.5b', 1.0], ['llama3.2:1b', 1.3], ['gemma2:2b', 1.6], ['qwen2.5:3b', 1.9], ['llama3.2:3b', 2.0],
  ['qwen2.5:7b', 4.7], ['llama3.1:8b', 4.9], ['gemma2:9b', 5.4], ['qwen2.5:14b', 9.0], ['gemma2:27b', 16], ['qwen2.5:32b', 20],
]
const SCALE = 30

export default function ModelFit({ t }) {
  const [vram, setVram] = useState(8)
  const budget = Math.round(vram * 9) / 10
  const fits = MODELS.filter(([, size]) => size * 1.2 <= budget)
  const best = fits.at(-1)[0]
  return (
    <section id="fit" className="band blue">
      <div className="fit">
        <div>
          <h2>{t.title}</h2>
          <p>{t.body}</p>
          <label className="vram" htmlFor="vram">{t.slider}<output>{vram} GB</output></label>
          <input id="vram" type="range" min="2" max="32" step="2" value={vram} onChange={(e) => setVram(+e.target.value)} />
          <p className="best" aria-live="polite">{t.best}<strong>{best}</strong></p>
          <small>{t.note}</small>
        </div>
        <div className="bars" style={{ '--budget': budget / SCALE }}>
          <p className="budget"><span>{t.usable(budget.toFixed(1))}</span></p>
          {MODELS.map(([tag, size]) => (
            <div key={tag} className={tag === best ? 'bar best' : size * 1.2 <= budget ? 'bar' : 'bar no'}>
              <span>{tag}</span>
              <div><i style={{ width: `${size * 1.2 / SCALE * 100}%` }} /><b>{(size * 1.2).toFixed(1)}</b></div>
            </div>
          ))}
        </div>
      </div>
    </section>
  )
}
