import { useEffect, useMemo, useState } from 'react'
import content from './content.js'
import scenes from '../tools/scenes.js'
import { Glow, Reveal, Terminal, useScroll } from './motion.jsx'

const REPO = 'https://github.com/Kevin99872/EZmcp-Server'
const NAV = ['features', 'videos', 'guide', 'screenshots', 'faq', 'contribute']

function stored(key, fallback) {
  try { return localStorage.getItem(key) || fallback } catch { return fallback }
}
function store(key, value) {
  try { localStorage.setItem(key, value) } catch { /* private mode */ }
}

function Command({ text, lang }) {
  const [copied, setCopied] = useState(false)
  const copy = () => navigator.clipboard?.writeText(text).then(() => {
    setCopied(true)
    setTimeout(() => setCopied(false), 1500)
  })
  return (
    <div className="command">
      <code>{text}</code>
      <button type="button" onClick={copy}>{lang === 'zh' ? (copied ? '已複製' : '複製') : (copied ? 'Copied' : 'Copy')}</button>
    </div>
  )
}

function Section({ id, title, intro, children }) {
  return (
    <section id={id}>
      <Reveal className="heading">
        <span className="eyebrow">/ {id}</span>
        <h2>{title}</h2>
        {intro && <p className="intro">{intro}</p>}
      </Reveal>
      {children}
    </section>
  )
}

function Videos({ data, lang }) {
  const [id, setId] = useState(data.items[0].id)
  const current = data.items.find((v) => v.id === id)
  return (
    <Section id="videos" title={data.title} intro={data.intro}>
      <Reveal className="player">
        <div className="chips" role="tablist">
          {data.items.map((v, i) => (
            <button key={v.id} type="button" role="tab" aria-selected={v.id === id} onClick={() => setId(v.id)}>
              <b>0{i + 1}</b>{v.title}
            </button>
          ))}
        </div>
        <video key={`${id}-${lang}`} controls muted playsInline preload="metadata" poster={`./videos/${id}-${lang}.jpg`}>
          <source src={`./videos/${id}-${lang}.webm`} type="video/webm" />
        </video>
        <p>{current.description}</p>
      </Reveal>
    </Section>
  )
}

function Guide({ guide, lang }) {
  const [tab, setTab] = useState(guide.tabs[0].id)
  const current = guide.tabs.find((x) => x.id === tab)
  return (
    <Section id="guide" title={guide.title}>
      <div className="chips" role="tablist">
        {guide.tabs.map((x) => (
          <button key={x.id} type="button" role="tab" aria-selected={x.id === tab} onClick={() => setTab(x.id)}>
            {x.label}
          </button>
        ))}
      </div>
      <ol className="steps">
        {current.steps.map((s) => (
          <li key={s.title}>
            <h3>{s.title}</h3>
            <p>{s.body}</p>
            {s.command && <Command text={s.command} lang={lang} />}
          </li>
        ))}
      </ol>
    </Section>
  )
}

function Shots({ data, lang }) {
  const [open, setOpen] = useState(null)
  const src = (file) => `./shots/${lang === 'en' ? 'en/' : ''}${file}`
  useEffect(() => {
    const close = (e) => e.key === 'Escape' && setOpen(null)
    addEventListener('keydown', close)
    return () => removeEventListener('keydown', close)
  }, [])
  return (
    <Section id="screenshots" title={data.title}>
      <div className="grid shots">
        {data.items.map((s) => (
          <Reveal as="figure" key={s.file}>
            <button type="button" onClick={() => setOpen(s)}>
              <img src={src(s.file)} alt={s.caption} loading="lazy" width="1443" height="1022" />
            </button>
            <figcaption>{s.caption}</figcaption>
          </Reveal>
        ))}
      </div>
      {open && (
        <div className="lightbox" role="dialog" aria-label={open.caption} onClick={() => setOpen(null)}>
          <img src={src(open.file)} alt={open.caption} />
          <button type="button" className="close" autoFocus aria-label={lang === 'zh' ? '關閉' : 'Close'}>×</button>
        </div>
      )}
    </Section>
  )
}

export default function App() {
  const [lang, setLang] = useState(() => stored('lang', navigator.language.startsWith('zh') ? 'zh' : 'en'))
  const t = content[lang] ?? content.en
  const { active, progress } = useScroll(NAV)
  const runs = useMemo(() => scenes(lang).cli, [lang])

  useEffect(() => {
    document.documentElement.lang = lang === 'zh' ? 'zh-Hant' : 'en'
    document.title = t.meta.title
    store('lang', lang)
  }, [lang, t])

  return (
    <>
      <div className="backdrop" aria-hidden="true" />
      <header>
        <div className="progress" style={{ transform: `scaleX(${progress})` }} />
        <a className="brand" href="#top"><img src="./icon.svg" alt="" />EZmcp-Server</a>
        <nav>
          {NAV.map((id) => (
            <a key={id} href={`#${id}`} className={id === active ? 'on' : undefined}>{t.nav[id]}</a>
          ))}
        </nav>
        <div className="controls">
          <button type="button" className="lang" onClick={() => setLang(lang === 'zh' ? 'en' : 'zh')}>
            {lang === 'zh' ? 'English' : '中文'}
          </button>
          <a className="lang" href={REPO}>GitHub</a>
        </div>
      </header>

      <main id="top">
        <div className="hero">
          <div className="pitch">
            <span className="eyebrow">open source · Apache 2.0</span>
            <h1>{t.hero.title}</h1>
            <p>{t.hero.tagline}</p>
            <div className="actions">
              <a className="button primary" href="#guide">{t.hero.primary}</a>
              <a className="button" href={REPO}>{t.hero.secondary}</a>
            </div>
            <Command text={`git clone ${REPO}.git`} lang={lang} />
          </div>
          <Terminal key={lang} runs={runs} />
        </div>

        <div className="marquee" aria-label={t.frameworks.title}>
          <div>
            {[0, 1].map((copy) => (
              <ul key={copy} aria-hidden={copy === 1}>
                {t.frameworks.items.map((f) => <li key={f.name}>{f.name}</li>)}
              </ul>
            ))}
          </div>
        </div>

        <Section id="features" title={t.features.title}>
          <div className="grid bento">
            {t.features.items.map((f, i) => (
              <Glow key={f.title} delay={(i % 3) * 80}>
                <span className="number">{String(i + 1).padStart(2, '0')}</span>
                <h3>{f.title}</h3>
                <p>{f.body}</p>
              </Glow>
            ))}
          </div>
        </Section>

        <Section id="frameworks" title={t.frameworks.title} intro={t.frameworks.note}>
          <Reveal as="ul" className="frameworks">
            {t.frameworks.items.map((f) => (
              <li key={f.name}><strong>{f.name}</strong><span>{f.platform}</span></li>
            ))}
          </Reveal>
        </Section>

        <Videos data={t.videos} lang={lang} />
        <Guide guide={t.guide} lang={lang} />
        <Shots data={t.screenshots} lang={lang} />

        <Section id="limits" title={t.limits.title}>
          <Reveal as="ul" className="limits">{t.limits.items.map((x) => <li key={x}>{x}</li>)}</Reveal>
        </Section>

        <Section id="faq" title={t.faq.title}>
          {t.faq.items.map((x) => (
            <Reveal as="details" key={x.q}><summary>{x.q}</summary><p>{x.a}</p></Reveal>
          ))}
        </Section>

        <Section id="contribute" title={t.contribute.title} intro={t.contribute.body}>
          <ol className="steps">
            {t.contribute.steps.map((s) => (
              <li key={s.title}><h3>{s.title}</h3>{s.command && <Command text={s.command} lang={lang} />}</li>
            ))}
          </ol>
        </Section>
      </main>

      <footer>
        <p><a href={`${REPO}/blob/main/LICENSE`}>{t.footer.license}</a> · <a href={REPO}>GitHub</a> · <a href={`${REPO}/issues`}>Issues</a></p>
        <p>{t.footer.note}</p>
      </footer>
    </>
  )
}
