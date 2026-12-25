// Minimal MP4 writer: one H.264 track, one AAC track, index at the front so it can start playing while downloading.
const te = new TextEncoder()
const u8 = (...a) => new Uint8Array(a), u16 = (n) => u8(n >> 8 & 255, n & 255), u32 = (n) => u8(n >>> 24, n >> 16 & 255, n >> 8 & 255, n & 255)
const cat = (...p) => { const o = new Uint8Array(p.reduce((n, x) => n + x.length, 0)); let i = 0; for (const x of p) { o.set(x, i); i += x.length } return o }
const box = (type, ...p) => { const b = cat(...p); return cat(u32(b.length + 8), te.encode(type), b) }
const full = (type, v, flags, ...p) => box(type, u32(v * 2 ** 24 + flags), ...p)
const table = (n) => { const a = new Uint8Array(n.length * 4), d = new DataView(a.buffer); n.forEach((x, i) => d.setUint32(i * 4, x)); return a }
const zero = (n) => new Uint8Array(n)
const MATRIX = table([65536, 0, 0, 0, 65536, 0, 0, 0, 0x40000000])

export function mp4({ video, audio, avcC, asc, W, H, FPS }) {
  const vs = 512 * FPS, as = 48000, ms = 1000
  const vDur = video.length * 512, aDur = audio.length * 1024, dur = Math.round(Math.max(vDur / vs, aDur / as) * ms)
  // interleave by time; every sample is its own chunk
  const order = []; let v = 0, a = 0
  while (v < video.length || a < audio.length)
    order.push(a >= audio.length || (v < video.length && v / FPS <= a * 1024 / as) ? video[v++] : audio[a++])

  const desc = (tag, ...p) => { const b = cat(...p); return cat(u8(tag, 0x80, 0x80, b.length >> 7 | 0x80, b.length & 127), b) }
  const esds = full('esds', 0, 0, desc(3, u16(0), u8(0), desc(4, u8(0x40, 0x15, 0, 0, 0), u32(160000), u32(160000), desc(5, asc)), desc(6, u8(2))))
  const avc1 = box('avc1', zero(6), u16(1), zero(16), u16(W), u16(H), u32(0x480000), u32(0x480000), u32(0), u16(1), zero(32), u16(24), u16(0xffff), box('avcC', avcC))
  const mp4a = box('mp4a', zero(6), u16(1), zero(8), u16(2), u16(16), u32(0), u32(as * 65536), esds)
  const track = (id, isVideo, samples, scale, delta, entry) => {
    const n = samples.length
    return box('trak',
      full('tkhd', 0, 3, u32(0), u32(0), u32(id), u32(0), u32(Math.round(n * delta / scale * ms)), zero(8), u16(0), u16(0), u16(isVideo ? 0 : 256), u16(0), MATRIX, u32(isVideo ? W * 65536 : 0), u32(isVideo ? H * 65536 : 0)),
      box('mdia', full('mdhd', 0, 0, u32(0), u32(0), u32(scale), u32(n * delta), u16(0x55c4), u16(0)),
        full('hdlr', 0, 0, u32(0), te.encode(isVideo ? 'vide' : 'soun'), zero(12), te.encode((isVideo ? 'Video' : 'Audio') + '\0')),
        box('minf', isVideo ? full('vmhd', 0, 1, zero(8)) : full('smhd', 0, 0, zero(4)), box('dinf', full('dref', 0, 0, u32(1), full('url ', 0, 1))),
          box('stbl', full('stsd', 0, 0, u32(1), entry), full('stts', 0, 0, u32(1), u32(n), u32(delta)),
            ...(isVideo ? [full('stss', 0, 0, u32(samples.filter((s) => s.key).length), table(samples.flatMap((s, i) => s.key ? [i + 1] : [])))] : []),
            full('stsc', 0, 0, u32(1), u32(1), u32(1), u32(1)), full('stsz', 0, 0, u32(0), u32(n), table(samples.map((s) => s.d.length))),
            full('stco', 0, 0, u32(n), table(samples.map((s) => s.at ?? 0)))))))
  }
  const moov = () => box('moov', full('mvhd', 0, 0, u32(0), u32(0), u32(ms), u32(dur), u32(65536), u16(256), zero(10), MATRIX, zero(24), u32(3)),
    track(1, true, video, vs, 512, avc1), track(2, false, audio, as, 1024, mp4a))
  const ftyp = box('ftyp', te.encode('isom'), u32(512), te.encode('isomiso2avc1mp41'))
  let at = ftyp.length + moov().length + 8
  const size = order.reduce((n, s) => n + s.d.length, 8)
  for (const s of order) { s.at = at; at += s.d.length }
  return new Blob([ftyp, moov(), u32(size), te.encode('mdat'), ...order.map((s) => s.d)], { type: 'video/mp4' })
}
