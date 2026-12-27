# Website

React + Vite. Text lives in `src/content.js` (zh / en).

```
npm install
npm run dev
npm run build
```

## Publish on GitHub Pages

1. Push to `main`.
2. Repository Settings > Pages > Build and deployment > Source: **GitHub Actions**.
   Then run the "Deploy website" workflow once (Actions tab) if it did not run.

If the site ever shows the repository README instead, an old "pages build and deployment" run was
started again and replaced it. Run "Deploy website" once more to bring the site back.

`public/og.png` is the link preview: a 1200 x 630 screenshot of the page.

## Custom subdomain with Cloudflare

1. GitHub account Settings > Pages > **Add a domain**: verify your root domain with the TXT record GitHub shows
   (prevents others from claiming your subdomain).
2. Cloudflare DNS > Add record: type `CNAME`, name = your subdomain (for example `ezmcp`),
   target `kevin99872.github.io`, proxy status **DNS only** (grey cloud).
3. Repository Settings > Pages > Custom domain: enter the full subdomain, wait for the DNS check,
   then tick **Enforce HTTPS**.
4. Optional: after the certificate is issued you may switch the Cloudflare proxy on, with
   SSL/TLS mode **Full (strict)**. Leaving it DNS only is the simplest.

No `CNAME` file is needed when deploying through GitHub Actions; the asset paths are relative,
so no rebuild setting changes either.
