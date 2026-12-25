import { useEffect, useRef, useState } from 'react'

const still = () => matchMedia('(prefers-reduced-motion: reduce)').matches

// Fades its content in the first time it scrolls into view.
export function Reveal({ as: Tag = 'div', className = '', delay = 0, children, ...rest }) {
  const ref = useRef(null)
  const [seen, setSeen] = useState(false)
  useEffect(() => {
    const io = new IntersectionObserver(([e]) => {
      if (e.isIntersecting) { setSeen(true); io.disconnect() }
    }, { rootMargin: '0px 0px -8% 0px' })
    io.observe(ref.current)
    return () => io.disconnect()
  }, [])
  return (
    <Tag ref={ref} className={`reveal ${seen ? 'in' : ''} ${className}`} style={{ '--delay': `${delay}ms` }} {...rest}>
      {children}
    </Tag>
  )
}

// A card with a light that follows the pointer.
export function Glow({ children, className = '', ...rest }) {
  const move = (e) => {
    const box = e.currentTarget.getBoundingClientRect()
    e.currentTarget.style.setProperty('--x', `${e.clientX - box.left}px`)
    e.currentTarget.style.setProperty('--y', `${e.clientY - box.top}px`)
  }
  return <Reveal className={`glow ${className}`} onPointerMove={move} {...rest}>{children}</Reveal>
}

// Types each command, shows its real output, then moves to the next one.
export function Terminal({ runs }) {
  const [run, setRun] = useState(0)
  const [typed, setTyped] = useState(0)
  const [done, setDone] = useState(false)
  const current = runs[run % runs.length]

  useEffect(() => {
    if (still()) { setTyped(current.command.length); setDone(true); return }
    let timer
    if (typed < current.command.length) timer = setTimeout(() => setTyped(typed + 1), 65)
    else if (!done) timer = setTimeout(() => setDone(true), 350)
    else timer = setTimeout(() => { setRun(run + 1); setTyped(0); setDone(false) }, 3800)
    return () => clearTimeout(timer)
  }, [typed, done, run, current])

  return (
    <div className="terminal" aria-label={current.command}>
      <div className="bar"><i /><i /><i /><span>ezmcp</span></div>
      <pre>
        <span className="prompt">&gt; </span>{current.command.slice(0, typed)}<span className="caret" />
        {done && <span className="out">{'\n\n' + current.output}</span>}
      </pre>
    </div>
  )
}

// Which section is on screen, and how far down the page we are.
export function useScroll(ids) {
  const [active, setActive] = useState('')
  const [progress, setProgress] = useState(0)
  useEffect(() => {
    const update = () => {
      const max = document.documentElement.scrollHeight - innerHeight
      setProgress(max > 0 ? scrollY / max : 0)
      let current = ''
      for (const id of ids) {
        if (document.getElementById(id)?.getBoundingClientRect().top < innerHeight * 0.4) current = id
      }
      setActive(current)
    }
    update()
    addEventListener('scroll', update, { passive: true })
    return () => removeEventListener('scroll', update)
  }, [ids])
  return { active, progress }
}
