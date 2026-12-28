import { useEffect, useRef, useState } from 'react'
import content from './content.js'
import ModelFit from './ModelFit.jsx'
import PatchBay from './PatchBay.jsx'
import { Command, Tabs } from './ui.jsx'

const REPO = 'https://github.com/Kevin99872/EZmcp-Server'
const VERSION = '1.0.1'
const NAV = ['download', 'features', 'videos', 'guide', 'faq']
const PACKAGES = [
  { id: 'windows', name: 'Windows', needs: 'Windows 10 / 11 · x64', file: 'windows-x64-setup.exe', size: 45 },
  { id: 'mac', name: 'macOS', needs: 'macOS 14+ · Apple Silicon', file: 'macos-arm64.zip', size: 58 },
  { id: 'intel', name: 'macOS Intel', needs: 'macOS 14+ · x64', file: 'macos-x64.zip', size: 61 },
  { id: 'linux', name: 'Linux', needs: 'Ubuntu 22.04+ · Debian 12+ · x64', file: 'linux-x64.deb', size: 42 },
]
const link = (p) => `${REPO}/releases/download/v${VERSION}/EZmcp-Server-${VERSION}-${p.file}`
const system = /Android|iPhone|iPad/.test(navigator.userAgent) ? null
  : /Windows/.test(navigator.userAgent) ? 'windows' : /Linux/.test(navigator.userAgent) ? 'linux' : null

function stored(key, fallback) {
  try { return localStorage.getItem(key) || fallback } catch { return fallback }
}
function store(key, value) {
  try { localStorage.setItem(key, value) } catch { /* private mode */ }
}

function Features({ t, lang }) {
  const [id, setId] = useState(t.items[0].id)
  const dialog = useRef(null)
  const current = t.items.find((x) => x.id === id)
  const src = `./shots/${lang === 'en' ? 'en/' : ''}${id}.png`
  return (
    <section id="features" className="band white">
      <h2>{t.title}</h2>
      <div className="features">
        <div className="list">
          {t.items.map((x) => (
            <div key={x.id} className={x.id === id ? 'item on' : 'item'}>
              <h3><button type="button" aria-expanded={x.id === id} onClick={() => setId(x.id)}>{x.title}</button></h3>
              {x.id === id && <p>{x.body}</p>}
            </div>
          ))}
        </div>
        <button type="button" className="shot" aria-label={`${t.enlarge}: ${current.title}`} onClick={() => dialog.current.showModal()}>
          <img src={src} alt={current.title} width="1443" height="1022" />
        </button>
      </div>
      <dialog ref={dialog} onClick={() => dialog.current.close()}>
        <img src={src} alt={current.title} />
        <button type="button">{t.close}</button>
      </dialog>
    </section>
  )
}

function Videos({ t, lang }) {
  const [id, setId] = useState(t.items[0].id)
  const demo = id === 'demo' // the only one with sound, and an mp4
  return (
    <section id="videos" className="band dark">
      <h2>{t.title}</h2>
      <Tabs items={t.items} value={id} onChange={setId} label={t.title} />
      <div className="player">
        <video key={`${id}-${lang}`} controls muted={!demo} playsInline preload="metadata" poster={`./videos/${id}-${lang}.jpg`}>
          <source src={`./videos/${id}-${lang}.${demo ? 'mp4' : 'webm'}`} type={demo ? 'video/mp4' : 'video/webm'} />
        </video>
        <p>{t.items.find((x) => x.id === id).description}</p>
      </div>
    </section>
  )
}

function Guide({ t, lang }) {
  const [id, setId] = useState(t.tabs[0].id)
  return (
    <section id="guide" className="band white">
      <h2>{t.title}</h2>
      <Tabs items={t.tabs} value={id} onChange={setId} label={t.title} />
      <ol className="steps">
        {t.tabs.find((x) => x.id === id).steps.map((s) => (
          <li key={s.title}><h3>{s.title}</h3><p>{s.body}</p>{s.command && <Command text={s.command} lang={lang} />}</li>
        ))}
      </ol>
    </section>
  )
}

export default function App() {
  const [lang, setLang] = useState(() => stored('lang', navigator.language.startsWith('zh') ? 'zh' : 'en'))
  const t = content[lang] ?? content.en
  const mine = PACKAGES.find((p) => p.id === system)

  useEffect(() => {
    document.documentElement.lang = lang === 'zh' ? 'zh-Hant' : 'en'
    document.title = t.meta.title
    store('lang', lang)
  }, [lang, t])

  return (
    <>
      <header>
        <a className="brand" href="#top"><img src="./icon.svg" alt="" width="32" height="32" />EZmcp-Server</a>
        <nav>{NAV.map((id) => <a key={id} href={`#${id}`}>{t.nav[id]}</a>)}</nav>
        <button type="button" className="lang" onClick={() => setLang(lang === 'zh' ? 'en' : 'zh')}>{lang === 'zh' ? 'English' : '中文'}</button>
        <a className="lang" href={REPO}>GitHub</a>
      </header>

      <main id="top">
        <section className="band hero">
          <h1>{t.hero.title.map((part) => <span key={part}>{part}</span>)}</h1>
          <div className="pitch">
            <p>{t.hero.tagline}</p>
            <a className="button" href={mine ? link(mine) : '#download'}>{mine ? t.hero.get(mine.name) : t.hero.primary}</a>
          </div>
          <PatchBay t={t.patch} lang={lang} />
        </section>

        <section id="download" className="band white">
          <h2>{t.download.title}</h2>
          <ul className="packages">
            {PACKAGES.map((p) => (
              <li key={p.id} className={p.id === system ? 'mine' : undefined}>
                <a href={link(p)}><strong>{p.name}</strong><span>{p.needs}</span><em>{t.download.get} · {p.size} MB</em></a>
              </li>
            ))}
          </ul>
          <div className="unsigned">
            <p>{t.download.unsigned} <a href={`${REPO}/releases/download/v${VERSION}/SHA256SUMS.txt`}>SHA256SUMS.txt</a></p>
            <p><b>Windows</b>{t.download.windows}</p>
            <div><p><b>macOS</b>{t.download.mac}</p><Command text="xattr -dr com.apple.quarantine /Applications/EZmcp-Server.app" lang={lang} /></div>
          </div>
        </section>

        <Features t={t.features} lang={lang} />
        <ModelFit t={t.fit} />

        <section id="frameworks" className="band white">
          <h2>{t.frameworks.title}</h2>
          <p className="intro">{t.frameworks.note}</p>
          <ul className="frameworks">
            {t.frameworks.items.map((f) => <li key={f.name}><strong>{f.name}</strong><span>{f.platform}</span></li>)}
          </ul>
        </section>

        <Videos t={t.videos} lang={lang} />
        <Guide t={t.guide} lang={lang} />

        <section id="faq" className="band yellow">
          <div className="split">
            <div>
              <h2>{t.faq.title}</h2>
              {t.faq.items.map((x) => <details key={x.q}><summary>{x.q}</summary><p>{x.a}</p></details>)}
            </div>
            <div id="limits">
              <h2>{t.limits.title}</h2>
              <ul className="limits">{t.limits.items.map((x) => <li key={x}>{x}</li>)}</ul>
            </div>
          </div>
        </section>
      </main>

      <footer className="band dark">
        <svg className="loose" viewBox="0 0 1200 170" aria-hidden="true">
          <path d="M-20 20C180 210 420 170 600 95S900 20 985 88" />
          <g transform="translate(985 88) rotate(38)"><rect x="-4" y="-17" width="74" height="34" rx="6" /><rect x="70" y="-9" width="40" height="18" rx="3" /><rect x="110" y="-6" width="24" height="12" rx="6" /></g>
        </svg>
        <div className="split">
          <div><h2>{t.contribute.title}</h2><p>{t.contribute.body}</p><p><a href={REPO}>GitHub</a><a href={`${REPO}/issues`}>Issues</a><a href={`${REPO}/blob/main/LICENSE`}>{t.footer.license}</a></p></div>
          <Command text={t.contribute.commands} lang={lang} />
        </div>
        <small>{t.footer.note}</small>
      </footer>
    </>
  )
}
