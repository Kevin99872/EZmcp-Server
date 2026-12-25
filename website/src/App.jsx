import { useEffect, useState } from 'react'
import content from './content.js'

const REPO = 'https://github.com/Kevin99872/EZmcp-Server'
const THEMES = ['ocean', 'violet', 'emerald', 'sunset'] // same four as the app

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
      <h2>{title}</h2>
      {intro && <p className="intro">{intro}</p>}
      {children}
    </section>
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
          <figure key={s.file}>
            <button type="button" onClick={() => setOpen(s)}>
              <img src={src(s.file)} alt={s.caption} loading="lazy" width="1443" height="1022" />
            </button>
            <figcaption>{s.caption}</figcaption>
          </figure>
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
  const [theme, setTheme] = useState(() => stored('theme', 'ocean'))
  const t = content[lang] ?? content.en

  useEffect(() => {
    document.documentElement.lang = lang === 'zh' ? 'zh-Hant' : 'en'
    document.title = t.meta.title
    store('lang', lang)
  }, [lang, t])

  useEffect(() => {
    document.documentElement.dataset.theme = theme
    store('theme', theme)
  }, [theme])

  return (
    <>
      <header>
        <a className="brand" href="#top"><img src="./icon.svg" alt="" />EZmcp-Server</a>
        <nav>
          {['features', 'videos', 'guide', 'screenshots', 'faq', 'contribute'].map((id) => (
            <a key={id} href={`#${id}`}>{t.nav[id]}</a>
          ))}
        </nav>
        <div className="controls">
          {THEMES.map((x) => (
            <button key={x} type="button" className={`dot ${x}`} aria-label={x} aria-pressed={x === theme} onClick={() => setTheme(x)} />
          ))}
          <button type="button" className="lang" onClick={() => setLang(lang === 'zh' ? 'en' : 'zh')}>
            {lang === 'zh' ? 'English' : '中文'}
          </button>
        </div>
      </header>

      <main id="top">
        <div className="hero">
          <img src="./icon.svg" alt="EZmcp-Server" />
          <h1>{t.hero.title}</h1>
          <p>{t.hero.tagline}</p>
          <div className="actions">
            <a className="button primary" href="#guide">{t.hero.primary}</a>
            <a className="button" href={REPO}>{t.hero.secondary}</a>
          </div>
        </div>

        <Section id="features" title={t.features.title}>
          <div className="grid">
            {t.features.items.map((f) => (
              <article key={f.title}><h3>{f.title}</h3><p>{f.body}</p></article>
            ))}
          </div>
        </Section>

        <Section id="frameworks" title={t.frameworks.title} intro={t.frameworks.note}>
          <ul className="frameworks">
            {t.frameworks.items.map((f) => (
              <li key={f.name}><strong>{f.name}</strong><span>{f.platform}</span></li>
            ))}
          </ul>
        </Section>

        <Section id="videos" title={t.videos.title} intro={t.videos.intro}>
          <div className="grid videos">
            {t.videos.items.map((v) => (
              <article key={`${v.id}-${lang}`}>
                <video controls muted playsInline preload="metadata" poster={`./videos/${v.id}-${lang}.jpg`}>
                  <source src={`./videos/${v.id}-${lang}.webm`} type="video/webm" />
                </video>
                <h3>{v.title}</h3>
                <p>{v.description}</p>
              </article>
            ))}
          </div>
        </Section>

        <Guide guide={t.guide} lang={lang} />
        <Shots data={t.screenshots} lang={lang} />

        <Section id="limits" title={t.limits.title}>
          <ul className="limits">{t.limits.items.map((x) => <li key={x}>{x}</li>)}</ul>
        </Section>

        <Section id="faq" title={t.faq.title}>
          {t.faq.items.map((x) => (
            <details key={x.q}><summary>{x.q}</summary><p>{x.a}</p></details>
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
