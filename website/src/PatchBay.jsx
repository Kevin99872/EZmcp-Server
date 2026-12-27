import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { Copy } from './ui.jsx'

// Ids are the ones the CLI accepts (Frameworks.cs, AgentSpecs.cs).
const FRAMEWORKS = [
  ['ollama', 'ollama'], ['llamacpp', 'llama.cpp'], ['vllm', 'vLLM'], ['sglang', 'SGLang'], ['lmstudio', 'LM Studio'],
  ['koboldcpp', 'KoboldCpp'], ['strata', 'Strata'], ['mlxlm', 'mlx-lm'], ['mtplx', 'mtplx'], ['omlx', 'oMLX'],
]
const AGENTS = [
  ['opencode', 'OpenCode'], ['codex', 'Codex CLI'], ['qwen', 'Qwen Code'], ['vibe', 'Mistral Vibe'], ['goose', 'Goose'],
  ['cline', 'Cline CLI'], ['kilo', 'Kilo Code'], ['pi', 'Pi'], ['hermes', 'Hermes Agent'], ['aider', 'Aider'],
]
const SERVERS = ['Filesystem', 'Memory', 'Sequential Thinking', 'Fetch']
const START = { codex: 'codex --profile ezmcp', vibe: 'vibe --model ezmcp', hermes: 'hermes', aider: 'aider' }
const APPLE = ['mlxlm', 'mtplx', 'omlx']

function Jacks({ side, title, items, value, onChange, jackRef }) {
  return (
    <fieldset className={`jacks ${side}`}>
      <legend>{title}</legend>
      {items.map(([id, name]) => (
        <label key={id}>
          <input type="radio" name={side} value={id} checked={id === value} onChange={() => onChange(id)} />
          <span>{name}</span>
          <i ref={id === value ? jackRef : undefined} />
        </label>
      ))}
    </fieldset>
  )
}

const Wire = ({ name, groupRef }) => (
  <g className={`wire ${name}`} ref={groupRef}>
    <path className="shade" /><path className="cord" /><path className="shine" />
    <g className="plug"><circle r="11" /><circle r="4.5" /></g>
    <g className="plug"><circle r="11" /><circle r="4.5" /></g>
  </g>
)

// The cord hangs between its two plugs. On narrow screens the module sits above the jacks,
// so the cord runs up the gap between the two columns instead of across the other jacks.
function hang(group, [x0, y0, x1, y1], stacked) {
  const sag = 36 + Math.hypot(x1 - x0, y1 - y0) * 0.32
  const d = stacked
    ? `M${x0} ${y0}C${x0 + (x1 - x0) * 1.2} ${y0 + 34} ${x1} ${y0 - 10} ${x1} ${Math.max(y0 - 60, y1)}L${x1} ${y1}`
    : `M${x0} ${y0}C${x0} ${y0 + sag} ${x1} ${y1 + sag} ${x1} ${y1}`
  group.querySelectorAll('path').forEach((p) => p.setAttribute('d', d))
  const [a, b] = group.querySelectorAll('.plug')
  a.setAttribute('transform', `translate(${x0} ${y0})`)
  b.setAttribute('transform', `translate(${x1} ${y1})`)
}

export default function PatchBay({ t, lang }) {
  const [framework, setFramework] = useState('ollama')
  const [agent, setAgent] = useState('codex')
  const panel = useRef(null)
  const jackIn = useRef(null), portIn = useRef(null), wireIn = useRef(null)
  const jackOut = useRef(null), portOut = useRef(null), wireOut = useRef(null)
  const shown = useRef(null)

  const measure = () => {
    const box = panel.current.getBoundingClientRect()
    const at = (ref) => {
      const r = ref.current.getBoundingClientRect()
      return [r.left + r.width / 2 - box.left, r.top + r.height / 2 - box.top]
    }
    return [[...at(jackIn), ...at(portIn)], [...at(jackOut), ...at(portOut)]]
  }
  const draw = (ends) => {
    shown.current = ends
    const stacked = panel.current.clientWidth < 720 && ends[0][1] > ends[0][3]
    hang(wireIn.current, ends[0], stacked)
    hang(wireOut.current, ends[1], stacked)
  }

  // Move the plugs from the old jack to the new one.
  useLayoutEffect(() => {
    const from = shown.current
    const to = measure()
    if (!from || matchMedia('(prefers-reduced-motion: reduce)').matches) { draw(to); return }
    let frame
    const start = performance.now()
    const step = (now) => {
      const p = Math.min((now - start) / 380, 1)
      const k = 1 - (1 - p) ** 3
      draw(to.map((w, i) => w.map((v, j) => from[i][j] + (v - from[i][j]) * k)))
      if (p < 1) frame = requestAnimationFrame(step)
    }
    frame = requestAnimationFrame(step)
    return () => cancelAnimationFrame(frame)
  }, [framework, agent])

  useEffect(() => {
    const ro = new ResizeObserver(() => draw(measure()))
    ro.observe(panel.current)
    document.fonts?.ready.then(() => panel.current && draw(measure()))
    return () => ro.disconnect()
  }, [])

  const name = (list, id) => list.find((x) => x[0] === id)[1]
  const commands = [
    `ezmcp framework ${framework}`,
    framework === 'ollama' ? 'ezmcp models pull' : 'ezmcp download <repo>',
    `ezmcp agent ${agent}`,
  ]
  const noMcp = agent === 'aider' || (agent === 'codex' && framework === 'llamacpp')
  const notes = [
    framework !== 'ollama' && t.notes.repo,
    APPLE.includes(framework) && t.notes.apple,
    agent === 'aider' && t.notes.aider,
    agent === 'hermes' && t.notes.hermes,
    agent === 'codex' && framework === 'llamacpp' && t.notes.codexLlama,
  ].filter(Boolean)
  const tested = framework !== 'ollama' ? 'untested' : agent === 'hermes' ? 'partly' : 'tested'
  const start = agent === 'cline' ? `cline -P ezmcp -m <${lang === 'zh' ? '模型' : 'model'}>` : START[agent]

  return (
    <div className="panel" ref={panel} role="group" aria-label={t.label}>
      <b className="screw" /><b className="screw" /><b className="screw" /><b className="screw" />
      <Jacks side="in" title={t.frameworks} items={FRAMEWORKS} value={framework} onChange={setFramework} jackRef={jackIn} />
      <div className="module">
        <i className="port left" ref={portIn} /><i className="port right" ref={portOut} />
        <div className="plate"><img src="./icon.svg" alt="" width="30" height="30" /><strong>EZmcp-Server</strong><Copy text={commands.join('\n')} lang={lang} /></div>
        <div className="screen" aria-live="polite">
          <p className="route">{name(FRAMEWORKS, framework)} → {name(AGENTS, agent)}</p>
          <pre>{commands.join('\n')}</pre>
          <p>{start ? <>{t.start}<code>{start}</code></> : t.script}</p>
          {notes.map((n) => <p key={n} className="warn">{n}</p>)}
        </div>
        <p className={`lamp ${tested}`}><i />{t[tested]}</p>
        <div className={`servers ${noMcp ? 'off' : ''}`}>
          <p>{noMcp ? t.serversOff : t.servers}</p>
          <ul>{SERVERS.map((s) => <li key={s}><i />{s}</li>)}</ul>
        </div>
      </div>
      <Jacks side="out" title={t.agents} items={AGENTS} value={agent} onChange={setAgent} jackRef={jackOut} />
      <svg className="wires" aria-hidden="true"><Wire name="a" groupRef={wireIn} /><Wire name="b" groupRef={wireOut} /></svg>
    </div>
  )
}
