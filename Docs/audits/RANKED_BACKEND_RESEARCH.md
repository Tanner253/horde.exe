# HORDE.EXE ranked mode: backend research and proposal

Date of research: 2026-12-09. Read-only audit; nothing was built, deployed, installed or signed up for.
Prices and limits below were read from the vendors' own pages on that date unless marked "recalled" or "not verified".

Contents
0. What the repo says today (facts the design depends on)
1. Wallet sign-in from a plain page
2. Hosting options, prices, recommended stack, monthly cost
3. Data model and API
4. Anti-abuse beyond replay
5. Legal and tax flags (questions for a professional)
6. What comparable games do
7. What I could not verify
8. Sources

---

## 0. What the repo says today

Checked by reading files; nothing was run.

| Fact | Evidence |
|---|---|
| The site is static files only. No server code, no `api/` folder, no network calls from the game. | `Tools/web/page/vercel.json` (headers only); grep for `UnityWebRequest`, `fetch(`, `XMLHttpRequest`, `wallet`, `solana`, `phantom`, `leaderboard` in `Assets/Scripts`, `Assets/Plugins`, `Tools/web` found no game networking (only `Tools/web/cold.mjs:18`, a local test driver). |
| The page-to-game bridge is 7 one-line functions, all game-to-page (ready, progress, DPR, insets, coarse pointer, fullscreen). There is no page-to-game call path yet apart from `SendMessage`. | `Assets/Plugins/WebGL/Horde.jslib:1-14`; C# imports at `Assets/Scripts/Ui.cs:36-40`, `Assets/Scripts/WebWarm.cs:12-13`. |
| The page stores the Unity instance in a global: `window.game = u`. Anyone can call `game.SendMessage(...)` from the console. | `Tools/web/page/index.html:73`. |
| The deploy root is `Builds/Web` (it holds `.vercel/`); the build script copies only the top-level files of `Tools/web/page` into it. A future `api/` folder would not be copied by the current script. | `Assets/Editor/WebBuild.cs:141` (`Directory.GetFiles("Tools/web/page")`), `Builds/Web/.vercel/`. |
| Build files are not content-hashed: `nameFilesAsHashes = false`; the page loads fixed names `Build/Web.*.br`. | `Assets/Editor/WebBuild.cs:123`, `Tools/web/page/index.html:63-65`. |
| The compressed build is about 68 MB (`Web.data.br` 63.3 MB, `Web.wasm.br` 7.9 MB). | `Builds/Web/Build/` listing; `Builds/web_result.txt`. |
| Ranked mode does not exist in code. | grep `ranked` in `Assets/Scripts`: one comment, `Game.cs:126`. `Docs/BALANCE_HARD.md:490`: "Ranked mode. It does not exist yet". |
| The seed gives equal conditions, not a replay. Combat and effects rolls use `UnityEngine.Random`. | `Assets/Scripts/Rng.cs:3-4`; `Docs/GAME_DESIGN.md:88`. |
| The simulation step depends on frame time in the browser (1 to 6 sub-steps of `Time.deltaTime / steps`, capped at 0.05 s). The bench uses a fixed 1/30 s step instead. | `Assets/Scripts/Game.cs:1647-1648`; `Assets/Scripts/Bench.cs:229-230`. |
| There is no input log and no checkpoint code. | grep `checkpoint|Resume` in `Assets/Scripts`: only the pause menu label `Hud.Menus.cs:378`. |
| A per-wave ledger exists (16 income sources, 10 sinks, supply before/after, holdings, live peak, clear time) with a balance check and a CSV form. | `Assets/Scripts/Ledger.cs:6-7, 21-31, 104-122`. |
| The design already says the ledger is not tamper-proof and a bounty needs manual review. | `Docs/GAME_DESIGN.md:496`. |
| The shipping web build contains the autopilot and, when the address ends in `?probe`, an object with `SendMessage` hooks that grant supply, start the autopilot, spawn, wipe and force waves. Debug grants are booked as `Source.Debug`. | `Assets/Scripts/Probe.cs:17, 38-46, 86-89, 98`; `Assets/Scripts/Game.Bot.cs`, `Game.Skilled.cs`. |
| Game speed can be changed (1x to 3x) and the game can be paused. | `Assets/Scripts/Game.cs:505, 526, 540`. |
| A run to wave 30 takes 100 to 160 minutes of play. | `Docs/GAME_DESIGN.md:60, 728`. |
| On one seed the skilled autopilot's score may vary by up to 12% across repeats (a design target, so the sim is noisy on purpose today). | `Docs/BALANCE_HARD.md:161`. |
| Permanent perks are stored in `PlayerPrefs` (browser storage, editable by the player). | `Assets/Scripts/Meta.cs:13, 28-30`. |

What follows from these facts:

1. "Re-simulate the run on a server" cannot work with today's build. It needs, in the game: a fixed step in ranked, every gameplay roll on seeded streams, a tick-stamped input log, and a way to feed the log back in. This is game work, not backend work, and the backend design below assumes it gets done. Until then the server can only do ledger arithmetic and timing checks.
2. A headless native build and the browser's WebAssembly build may not produce the same floating-point results (transcendental functions come from different maths libraries). Unity's own issue tracker says WebAssembly physics will not match other platforms. The safest verifier runs **the same `.wasm` the player ran**, in headless Chromium. A native Linux `-batchmode -nographics` verifier is faster but must first pass a cross-platform determinism test on a corpus of runs. This choice drives the worker's size (Chromium wants about 1.6 GB RAM).
3. The task's sizing (30 to 300 s CPU, about 1 GB) is an assumption. I searched the docs and text files in the repo for a recorded `sim/real` figure (`Bench.cs` prints one per run) and found none. A 160-minute run fits in 300 s only if the headless sim runs at 32x real time or better with up to 2,600 infected alive. **Measure this before choosing a plan**; the cost tables give a range.

---

## 1. Wallet sign-in from a plain page

### 1.1 How it works

Two ways to get a signature, one server check.

**A. Wallet Standard `solana:signIn` (Sign In With Solana, SIWS).**
The page asks the server for sign-in input (domain, statement, nonce, issued-at, expiry, chain id), passes it to the wallet's `signIn`, and the wallet builds the text itself, shows it and signs it. The output is `{ account, signedMessage, signature }`. The server checks it with `verifySignIn(input, output)` from `@solana/wallet-standard-util` (1.2.0 on npm today), which parses the signed text, compares every field with the input and verifies the ed25519 signature. Source: Phantom's SIWS spec repo.
- Phantom checks SIWS-shaped messages before it prompts: the `domain` must be the page's exact host (with port if any) and the `uri` origin must match, otherwise it returns error `-32000` with no prompt. So the server must issue input for the host the player is actually on (production host, custom domain, preview URLs).
- Phantom's spec says `issuedAt` should be within 10 minutes of verification.
- The spec repo still says SIWS "currently works only on the Phantom extension, 23.11.0 or later". I could not confirm whether Solflare and Backpack expose `solana:signIn` today. Treat it as optional: detect the feature, do not depend on it.

**B. Connect, then `solana:signMessage` (works everywhere).**
The server composes the same human-readable text (below), the page asks the wallet to sign the UTF-8 bytes, and the server verifies the signature over exactly those bytes against the 32-byte public key decoded from the base58 address. Phantom's docs: Solana message signatures are ed25519 and can be verified with `tweetnacl`.

Message text to sign (SIWS layout, so wallets that recognise it render it well):

```
horde-exe.vercel.app wants you to sign in with your Solana account:
<base58 address>

Sign in to HORDE.EXE ranked. This is free and cannot move funds.

URI: https://horde-exe.vercel.app
Version: 1
Chain ID: mainnet
Nonce: <server nonce>
Issued At: <ISO time>
Expiration Time: <ISO time, +10 min>
```

**Finding wallets with no framework.**
- Wallet Standard: wallets announce themselves with window events; `getWallets()` from `@wallet-standard/app` (1.1.1) does the handshake. It is plain JavaScript. Bundle it once into a single same-origin file (no CDN script tag; a third-party script on this page could swap the message). Do not dispatch `wallet-standard:app-ready` by hand (Ledger's docs warn it throws inside wallets). Check each wallet's `features` for `standard:connect`, `solana:signMessage`, `solana:signIn` before calling.
- Legacy fallback: `window.phantom?.solana`, `window.solflare`, `window.backpack`, and last `window.solana` (several wallets fight over it). Phantom: `provider.signMessage(encodedMessage, "utf8")`.
- The page must never call `signTransaction`, `signAndSendTransaction` or `signAllTransactions`. Put that in a code comment and a test: the ranked page has no code path that can ask for a transaction.

**Server verification on a Node function (pick one):**

| Library | Version today | Note |
|---|---|---|
| `tweetnacl` | 1.0.3 (Unlicense, last release 2023) | `nacl.sign.detached.verify(msgBytes, sigBytes, pubkeyBytes)`. The one Phantom documents. Stable, audited, no dependencies. |
| `@noble/ed25519` | 3.3.0 (MIT) | `verifyAsync(sig, msg, pub)`. Maintained, small. |
| `bs58` | 6.0.0 | Decode the address to 32 bytes; reject any other length. |
| `@solana/wallet-standard-util` | 1.2.0 | `verifySignIn` for path A. |
| Node built-in WebCrypto | recalled, not checked today | `crypto.subtle.verify('Ed25519', ...)` exists in current Node; zero dependencies. Test on the Vercel runtime before relying on it. |

Checks the verify endpoint must make, in order: body size and types; address decodes to 32 bytes; the signed text parses and its domain is on the server's allow-list, its address equals the claimed address, chain id is mainnet, issued-at within 10 minutes, not expired; nonce exists and is unused (atomic get-and-delete); signature verifies over the exact bytes; wallet not banned. Only then create the session.

### 1.2 Nonce and replay protection

- Nonce: 16 random bytes, base58 or hex (SIWS wants at least 8 alphanumeric characters). Store in Redis: `SET nonce:<n> <ip-hash> EX 600 NX`. Verify uses `GETDEL`, so a nonce works once.
- The signed text names the domain, so a signature phished on another site fails the domain check; Phantom also refuses a SIWS text whose domain is not the page's.
- A captured signature is useless after first use (nonce gone) and after 10 minutes (expiry).
- Store only the public address. Nothing else from the wallet is requested or kept.

### 1.3 Session tokens and how the Unity build passes them

Recommendation: **opaque token in an HttpOnly cookie, same origin, the page does the network calls.**

- On verify, the server makes 32 random bytes, stores only their SHA-256 with the wallet, expiry (24 h, renewable to 7 days), IP hash and device id, and sets `Set-Cookie: hs=<token>; HttpOnly; Secure; SameSite=Strict; Path=/api; Max-Age=86400`.
- Opaque beats a JWT here: a ban or a logout takes effect at once, and there is no signing key to leak. The lookup is one Redis or Postgres read per call.
- Keep the API on the same origin as the game (`/api/*` in the same Vercel project, or a rewrite to a second project). Wallet in-app browsers and Safari block third-party cookies, so a separate API domain would break sessions.
- CSRF: `SameSite=Strict`, require `Content-Type: application/json`, and check the `Origin` header on every POST.
- The game never sees the token. Add to `Horde.jslib` one function, for example `HordeApi(id, method, path, bodyPtr)`, which calls a page function that does `fetch(path, { credentials: 'same-origin' })` and answers with `game.SendMessage('Net', 'OnApi', json)`. Add `HordeWallet(action)` for connect/sign-in/sign-out. `UnityWebRequest` from C# would also send the cookie on same-origin calls; the jslib route keeps wallet and network code in one small JS file.
- Honest limit: the browser is hostile, so the cookie only proves "the holder of this wallet signed in from this browser". It does not make anything the client sends true. A player can call the API by hand with their own cookie. Every claim in a submission must be checked on the server.

### 1.4 Desktop

Phantom, Solflare and Backpack extensions register with the Wallet Standard and inject their legacy objects. Flow: click RANKED, pick wallet, approve connect, approve the sign-in text. One or two prompts.
Ledger-backed accounts: plain message signing has been a long-standing gap on Solana hardware wallets; search results from Solana's docs mention an off-chain message option in `solana:signIn` 1.1.0 that not every wallet supports. I could not open the Solana docs today (HTTP 429). Assume Ledger users may fail to sign in at launch and say so in the UI.

### 1.5 Phones

| Situation | What works | Notes |
|---|---|---|
| Player opens the game inside a wallet app's browser (Phantom, Solflare, Backpack) | Same code as desktop: the app injects the provider. | Send them there with a tappable link: Phantom `https://phantom.com/ul/browse/<url-encoded page>?ref=<url-encoded origin>` (older `phantom.app` paths still work), Solflare `https://solflare.com/ul/v1/browse/<url>?ref=<ref>`, Backpack has an equivalent under `https://backpack.app/ul/...` (exact path not confirmed). The docs say these links must be tapped by the user, not pasted into a browser, and need no prior connect. |
| Android, Chrome, wallet app installed | Mobile Wallet Adapter: `@solana-mobile/wallet-standard-mobile` (0.7.1) `registerMwa(...)` makes MWA appear as a Wallet Standard wallet. | Android Chrome only. Not Firefox, Brave or Opera, and not any iOS browser (Solana Mobile docs). Use 0.5.0 or later (Chrome Local Network Access broke older versions). |
| iPhone Safari, or any phone browser with no injected wallet | (a) Tap "Open in Phantom / Solflare / Backpack" and play inside the wallet's browser. (b) Deep-link connect plus signMessage (`.../ul/v1/connect`, then `.../ul/v1/signMessage`): encrypted with an X25519 key pair, two app switches, and the wallet returns to a `redirect_link`, which opens the site again. | (b) reloads the page, so do sign-in on a light page **before** the 68 MB game loads, keep the pending state in `sessionStorage`, then start the game. (b) is the only way to play in real Safari with a wallet on iOS. |
| Any phone, any wallet (stretch) | Device-link code: the phone shows a short code; the player opens `/link?code=XXXX` in any wallet browser or on desktop and signs "Link device XXXX to HORDE.EXE ranked"; the phone polls and gets a session. | Same idea as the OAuth device flow. Risk is device-code phishing; the harm is limited to scores posted under the victim's wallet, since no funds or transactions are involved. Show the code inside the signed text. |

What a phone player without an in-app wallet browser has to do, in plain words: install a wallet app, then either tap "Open in wallet" on the title screen and play inside the wallet's browser, or (Android Chrome only) approve the sign-in in the wallet app and come back. Casual play needs none of this.

Not tested and worth a device pass before promising phones for ranked: whether the 68 MB WebGL 2 build loads and holds frame rate inside each wallet's in-app browser (memory ceilings in iOS web views, no fullscreen or orientation lock there; `index.html:48-56` relies on `requestFullscreen`).

---

## 2. Hosting options and prices

### 2.1 API functions: Vercel

| | Hobby | Pro |
|---|---|---|
| Price | Free | $20 per developer seat per month, includes $20 usage credit |
| Terms | "You shall only use the Services under a Hobby plan for your personal or non-commercial use." (Terms of Service, section 4). Fair-use page: Hobby is "restricted to non-commercial personal use only"; commercial use needs Pro or Enterprise. | Commercial use allowed |
| Function max duration | 300 s | 300 s default, 800 s max, 1,800 s in beta |
| Function memory / CPU | 2 GB / 1 vCPU | up to 4 GB / 2 vCPU |
| Included per month | 1,000,000 invocations, 4 hours Active CPU, 360 GB-hours memory, 100 GB Fast Data Transfer, 1,000,000 CDN requests | Pricing page: 1 TB transfer and 10,000,000 edge requests included; functions usage-based |
| Over the limit | The feature is paused, usually for 30 days | Billed: Active CPU from $0.128/hour, memory from $0.0106/GB-hour, $0.60 per million invocations, transfer from $0.15/GB |
| Request body | 4.5 MB (20 MiB beta needs Pro and the 4 GB size) | same |
| Bundle size | 250 MB uncompressed (5 GB "large functions" beta) | same |

Points that matter here:
- **Commercial use.** A game that pays a prize may count as commercial, more so if it promotes anything. The page section that defines commercial use did not render in my fetch; a community post quotes it as use "for the financial gain of anyone involved". Either get Vercel's answer in writing or budget $20 a month for Pro. I recommend Pro before any prize is announced; a paused Hobby team mid-season would be worse than the fee.
- **Bandwidth is the real Hobby limit, not functions.** One first visit downloads about 71 MB, so 100 GB is roughly 1,400 new players a month. Pro's 1 TB is roughly 14,000; past that each new player costs about $0.011. If traffic grows, serve `Build/*.br` from object storage with free egress (Cloudflare R2: 10 GB free, egress free, storage $0.015 to $0.0185/GB-month) and keep the page and API on Vercel.
- **Do not run the verifier in Vercel functions.** Hobby's 4 Active CPU-hours a month is 48 to 480 verifications in total. On Pro it works on paper (800 s, 4 GB, and Vercel documents headless Chromium via `@sparticuz/chromium`), but costs about $0.15 per CPU-hour against about $0.046 on Fly, with a hard timeout.

### 2.2 Postgres

| Service | Free tier | First paid step |
|---|---|---|
| Neon | $0, no card. 100 CU-hours per project per month, storage 1 GB per project per the pricing page read today (an older docs page says 0.5 GB), 5 GB egress, autoscale to 2 CU, **suspends after 5 minutes idle (cannot be turned off)**, 6 hours of restore history. | Launch: no minimum, $0.106/CU-hour, $0.35/GB-month, 500 GB egress included, 7 days restore. Always-on at 0.25 CU is about 180 CU-hours, about $19 a month. |
| Supabase | $0. 500 MB database, 5 GB egress, 2 active projects, **paused after 1 week of inactivity**. | Pro $25/month: 8 GB disk, 250 GB egress, $10 compute credit. |
| Vercel Postgres | Recalled, not checked today: the product moved to the Vercel Marketplace and is provided by Neon, billed through Vercel. Same engine and limits as Neon. | |
| Render Postgres | Free: 256 MB RAM (storage and expiry not on the pricing page). | $6/month (0.1 CPU, 256 MB), $19 (0.5 CPU, 1 GB). |

Recommendation: Neon. It fits serverless functions (HTTP driver `@neondatabase/serverless` 1.2.2, no connection pool to manage), costs nothing in a pilot, and scales by usage. Consequence of the free tier: 100 CU-hours is 400 hours at 0.25 CU, less than a month of always-on (720 h). Nothing may poll the database every few seconds; the verifier must be woken by the submit call or poll slowly.

### 2.3 KV and rate limiter

Upstash Redis free tier: 500,000 commands a month, 250 MB, 10 GB bandwidth, 1 database. Pay-as-you-go: $0.20 per 100,000 commands, $0.25/GB. Fixed plans from $10/month (250 MB). `@upstash/ratelimit` 2.2.4 and `@upstash/redis` 1.41.1 are HTTP clients made for serverless.
Use it for nonces, session lookups and rate-limit counters. At about 2 commands per API call the free tier covers roughly 100 ranked runs a day; see the cost table.

### 2.4 Where to run verification jobs

Each job: 30 to 300 s of one core, 1 to 2 GB RAM (headless Chromium plus the game; a native headless player would need less).

| Option | Price read today | Fit |
|---|---|---|
| **Fly.io Machines** | `performance-1x` 2 GB: $33/month running, billed per second (about $0.046/hour). `shared-cpu-2x` 2 GB: $13.39/month; `shared-cpu-1x` 1 GB: $6.70/month. Stopped machines: $0.15/GB-month of root disk. Egress $0.02/GB (NA/EU). Free plan: $5 of usage a month after adding a card (as reported by the pricing page; confirm). | **Best fit.** Start a machine when work arrives, stop when the queue is empty, pay per second. Use `performance` CPUs: Fly's shared vCPUs are held to 6.25% of a core once a burst balance (max 500 s) runs out, which a queue of CPU-bound jobs will exhaust. |
| Render | Background worker or web service: $7/month (0.5 CPU, 512 MB), **$25/month (1 CPU, 2 GB)**, $85 (2 CPU, 4 GB). Cron jobs billed per minute, prorated by the second: $0.00058/min at 1 CPU/2 GB (about $0.035/hour). Workspace: Hobby $0, Pro $25/month. | Good and simple. An always-on $25 worker gives 720 CPU-hours a month, enough for about 280 to 2,900 verifications a day at 300 s to 30 s each. A cron job every few minutes is the cheap variant. |
| Railway | Usage: $0.00000772 per vCPU-second (about $20 per vCPU-month), $0.00000386 per GB-second (about $10 per GB-month), egress $0.05/GB. Hobby $5/month including $5 usage; Pro $20/month including $20. Free plan: 1 vCPU / 0.5 GB (too small). | Fine. About $0.042/hour for 1 vCPU + 1 GB while busy, but an idle always-on worker still pays for its memory. |
| Small VPS | Hetzner raised cloud prices twice in 2026 and sources disagree on the current list (shared 2 vCPU / 4 GB reported between about 5.49 and 6.49 EUR/month; CPX22 about 19.5 to 20 EUR); reports of new-customer and stock limits. Not confirmed on hetzner.com today. | Cheapest per CPU-hour at steady high volume (a 4-core box is 2,880 CPU-hours a month), but it is a server to patch, and it is one machine. Reasonable at 10,000 verified runs a day; overkill before. |
| Vercel function | See 2.1: Hobby 300 s, 2 GB, 1 vCPU, 4 CPU-hours a month. Pro 800 s, 4 GB, 2 vCPU, about $0.15 per CPU-hour at 2 GB. | Only as a stopgap on Pro. Not on Hobby. |
| GitHub Actions as a batch verifier | Standard runners in public repositories are free. Private: Free plan includes $12 of compute a month (about 2,000 Linux 2-core minutes at $0.006/min), Pro and Team $18. A self-hosted-runner fee announced for March 2026 was postponed. | Usable for a pilot's nightly "re-check today's top 20". Not a production verifier: GitHub's terms list using Actions "as part of a serverless application" as disproportionate burden; scheduled workflows start late and stop after 60 days without repo activity (recalled); a public repo would publish the verifier. |

### 2.5 Recommended stack

| Part | Choice | Why |
|---|---|---|
| Page, build files, API | Vercel, same project as today, **Pro** before any prize is announced | Already there; same-origin API keeps cookies first-party; Pro removes the commercial-use question |
| API runtime | Node functions under `/api`, plain handlers, no framework | Small surface; `tweetnacl`, `bs58`, `@upstash/ratelimit`, `@neondatabase/serverless` |
| Database | Neon Postgres (Free, then Launch) | Serverless driver, usage pricing |
| Nonces, sessions cache, rate limits | Upstash Redis (Free, then pay-as-you-go) | HTTP client, atomic `GETDEL`, ready-made limiter |
| Replay blobs | Vercel Blob or Cloudflare R2, private bucket, key = run id | Keeps large rows out of Postgres; body limit on functions is 4.5 MB, so gzip the log in the page (`CompressionStream`) or upload by presigned URL |
| Verifier | One Docker image on Fly.io, `performance-1x` 2 GB, auto-stop; pulls work from Postgres with `SELECT ... FOR UPDATE SKIP LOCKED`, woken by a call from the submit function | Per-second billing, scale to zero, no queue service to add |
| Verifier content | Headless Chromium running the pinned WebGL build for the ticket's build hash with rendering off, fed the input log; or a native Linux player if it passes a cross-platform determinism test | Same floats as the player's browser |
| Admin | A password-protected static page that calls the admin endpoints; CSV export | Payouts are by hand; nothing in the system can send tokens |

Deployment note: `WebBuild.cs:141` copies only top-level files from `Tools/web/page`. The API needs its own folder that the deploy step also copies (or a second Vercel project behind a rewrite from `/api/*`).

### 2.6 Monthly cost

Assumptions, stated so they can be changed:
- About 20 API calls per ranked run (ticket, one heartbeat per wave, submit, a few reads), 30 ms CPU each, 2 Redis commands each. Leaderboard reads are CDN-cached.
- Verification 30 to 300 s per run on Fly `performance-1x` at $0.046/hour. "Tiered" means: verify every run that would enter the season top 100 or the day's top 10, every flagged run, and a 5% random sample. "All" means every run.
- Ledger rows about 5 KB per run in Postgres; input log about 100 KB per run in object storage (a guess; no input log exists yet).
- Vercel Pro taken at all three sizes for the terms reason; subtract $20 if Vercel confirms Hobby is acceptable.
- First-visit downloads are inside Pro's 1 TB at the first two sizes.

| | 100 runs/day | 1,000 runs/day | 10,000 runs/day |
|---|---|---|---|
| API calls / month | 60,000 | 600,000 | 6,000,000 |
| Vercel Pro | $20 (usage inside credit) | $20 (usage inside credit) | $20 + about $0 to $10 function usage; **plus transfer**: beyond about 14,000 new players a month, about $11 per extra 1,000, unless build files move to R2 |
| Neon | $0 (Free) | $5 to $20 (Launch; mostly compute staying awake) | $25 to $80 (0.25 to 1 CU always on, about 1.5 GB of new rows a month) |
| Upstash | $0 (about 120,000 commands) | about $2 to $4 | about $24 pay-as-you-go |
| Replay storage | $0 | about $0 to $1 | about $1 to $5, growing unless old replays are pruned |
| Verifier, tiered | all 100 a day: $1 to $12 | about 150 a day: $2 to $17 | about 700 a day: $8 to $80 |
| Verifier, all runs | $1 to $12 | $12 to $115 | $115 to $1,150 (a VPS or two is cheaper at this point) |
| **Total, tiered** | **about $21 to $32** | **about $30 to $62** | **about $80 to $220**, plus transfer overage |
| Total, all runs verified | about $21 to $32 | about $40 to $160 | about $185 to $1,290, plus transfer overage |

If the headless sim turns out slower than 32x real time, scale the verifier rows in proportion; nothing else changes.
A pilot with no prize can run at $0: Hobby, Neon Free, Upstash Free, verification by hand on the owner's PC with the existing bench.

---

## 3. Data model and API

### 3.1 Tables (Postgres)

Addresses are base58 text. Times are `timestamptz`. IPs are never stored raw: `ip_hash` is HMAC-SHA256 of the address with a server secret, `ip_prefix_hash` the same over the /24 (IPv4) or /48 (IPv6).

**wallets**
`address` PK, `first_seen`, `last_seen`, `status` (active | review | banned), `display_name` null, `tos_version`, `tos_accepted_at`, `age_confirmed_at`, `country_hint` (two letters from the edge header at sign-in), `chain_first_tx_at` null, `chain_tx_count_bucket` null, `chain_first_funder` null, `chain_checked_at` null, `note`.

**auth_nonces** (Redis in practice; table shown for completeness)
`nonce` PK, `created_at`, `expires_at`, `ip_hash`, `used_at` null.

**sessions**
`id` uuid PK, `token_hash` bytea unique, `wallet` FK, `created_at`, `expires_at`, `last_seen_at`, `revoked_at` null, `ip_hash`, `ip_prefix_hash`, `ua_hash`, `device_id` FK null, `wallet_client` (phantom | solflare | backpack | mwa | deeplink | other), `sign_method` (siws | message).

**devices**
`id` uuid PK, `fp_hash` bytea unique (HMAC of the client fingerprint with a server secret), `first_seen`, `last_seen`, `consent_at`, `coarse` jsonb (platform, GPU renderer hash, touch yes/no; nothing finer).

**wallet_devices**
PK (`wallet`, `device_id`), `first_seen`, `last_seen`, `session_count`. This is the table the top-N review reads.

**seasons**
`id` PK, `name`, `starts_at`, `ends_at`, `status` (scheduled | open | closed | review | final | paid), `ruleset_version`, `seed_mode` (daily | per_ticket), `tickets_per_wallet_per_day`, `prize_note` text, `frozen_at` null, `winner_wallet` null, `payout_tx_signature` null (typed in by the owner after paying by hand), `payout_recorded_at` null.

**season_days**
PK (`season_id`, `day`), `seed` int, `opens_at`, `closes_at`. The seed leaves the server only inside a ticket.

**builds**
`build_hash` PK (SHA-256 over the wasm, data, framework and bridge files), `version`, `released_at`, `status` (active | grace | retired), `verifier_image`.

**run_tickets**
`id` uuid PK, `wallet` FK, `session_id` FK, `device_id` null, `season_id`, `day`, `seed`, `build_hash` FK, `ruleset_version`, `issued_at`, `expires_at`, `started_at` null, `state` (issued | started | submitted | expired | abandoned | void), `resumes_used` smallint, `last_wave` smallint, `last_heartbeat_at`, `chain_hash` bytea (rolling hash of what the client has committed so far), `ip_hash`.
Unique partial index on (`wallet`) where `state` in (issued, started): one active ticket per wallet.

**run_heartbeats** (the per-wave ledger as claimed, stamped by the server clock)
PK (`ticket_id`, `wave`), `received_at`, `sim_time_s`, `pause_s`, `speed_changes`, `supply_before`, `supply_after`, `income` int[16], `spend` int[10], `holdings`, `holdings_lost`, `garrisoned`, `live_peak`, `clear_s`, `kills`, `score_after`, `input_chunk_sha256`, `chain_hash`.
Columns mirror `Ledger.Row` and the CSV header (`Ledger.cs:21-31, 104-110`).

**runs**
`id` uuid PK, `ticket_id` unique FK, `wallet`, `season_id`, `day`, `seed`, `build_hash`, `submitted_at`, `wall_seconds` (server: submit minus ticket start), `sim_seconds`, `pause_seconds`, `resumes`, `wave_reached`, `kills`, `score_claimed`, `score_verified` null, `status` (**pending | verified | rejected | flagged**), `reject_reason` null, `flag_kinds` text[], `replay_key`, `replay_sha256`, `replay_bytes`, `input_count`, `verify_attempts`, `verified_at`, `verifier_version`, `verify_cpu_ms`, `reviewed_by` null, `reviewed_at` null, `review_note` null.
Indexes: (`season_id`, `status`, `score_verified` desc, `submitted_at`), (`wallet`, `submitted_at` desc), unique (`season_id`, `seed`, `replay_sha256`) to refuse a copied replay.

**run_waves** (the ledger the verifier produced, for comparison with the claim)
PK (`run_id`, `wave`), same columns as `run_heartbeats` minus the hashes.

**flags**
`id` PK, `subject_type` (run | wallet | device | ip_prefix), `subject_id`, `kind` (ledger_mismatch | debug_income | wall_clock_short | wall_clock_long | resim_diverged | build_unknown | device_multi_wallet | ip_multi_wallet | new_wallet | shared_funder | input_rate | replay_similar | manual), `severity` smallint, `detail` jsonb, `created_at`, `resolved_at` null, `resolved_by` null, `resolution` null.

**bans**
`id` PK, `subject_type` (wallet | device | ip_prefix), `subject_id`, `reason`, `evidence_run_id` null, `created_at`, `created_by`, `expires_at` null, `lifted_at` null.

**payout_reviews** (the hand review of the top N)
PK (`season_id`, `rank`), `wallet`, `run_id`, `checks` jsonb (re-sim result, replay watched, device and IP overlap, wallet age, shared funder, sanctions screen date and result, live-run check), `decision` (eligible | disqualified | pending), `decided_by`, `decided_at`, `note`.

**admin_audit**
`id` PK, `at`, `actor`, `action`, `target`, `detail` jsonb, `ip_hash`. Every export, ban, override and freeze.

**leaderboard_snapshots**
PK (`season_id`, `taken_at`), `rows` jsonb. Taken at freeze and at final, so the published result cannot drift.

Retention: sessions 30 days after expiry; devices, IP hashes and heartbeats of unranked-by-the-end runs 90 days after season end; replays of the top 100 for a year, others 30 days.

### 3.2 Endpoints

All under the game's own origin. "Session" means the HttpOnly cookie. All POST bodies are JSON, size-capped, schema-checked, `Origin`-checked. Limits are starting values.

| Method and path | Auth | Rate limit | Does |
|---|---|---|---|
| `POST /api/auth/nonce` | none | 10/min and 60/hour per IP | Returns nonce, issued-at, expiry, domain, uri, statement, chain id. Stores the nonce for 10 min. |
| `POST /api/auth/verify` | none | 10/min per IP; 5/min per address | Body: address, signed message, signature, method, device fingerprint and consent flag, ToS version, age tick. Runs the checks in 1.1, burns the nonce, upserts wallet and device, sets the cookie. |
| `POST /api/auth/logout` | session | 10/min | Revokes the session. |
| `GET /api/me` | session | 60/min | Wallet, ban state, active ticket if any, tickets left today. |
| `GET /api/season` | none, CDN 60 s | edge | Open season, ruleset version, active build hashes, day open/close times. Never the seed. |
| `POST /api/ranked/ticket` | session | 3/hour and the season's daily cap per wallet; 10/day per device; 30/day per IP prefix | Body: build hash. Refuses if banned, season closed, build not active, or an active ticket exists (returns that one, counting a resume). Returns ticket id, seed, ruleset, expiry. |
| `POST /api/ranked/heartbeat` | session + ticket owner | 4/min per ticket | Body: ticket id, wave, sim time, pause time, ledger row, input chunk hash (or the chunk). Wave must be the next one. Stores the row with the server time and extends the chain hash. |
| `POST /api/ranked/submit` | session + ticket owner | 6/hour per wallet | Body: ticket id, summary, replay (gzip, under 3 MB) or an upload key. Idempotent per ticket. Runs the cheap checks (4.1), writes the run as pending, flagged or rejected, wakes the verifier. Returns run id and status. |
| `GET /api/leaderboard?season=&day=&limit=&cursor=` | none, CDN 30 s | edge; 60/min per IP at origin | Verified runs by score, ties by earlier submit. Pending runs may be shown marked "unverified" but never ranked for the prize. |
| `GET /api/runs/mine?season=&cursor=` | session | 30/min | The player's runs with status and reason. |
| `GET /api/runs/{id}` | none for verified runs | 60/min per IP | Summary and per-wave ledger. Publishing top replays lets the community check them (see 6). |
| `GET /api/admin/export?season=&status=&format=csv` | admin | 10/min | Runs, wallets, flags, device overlaps for the top N. Logged. |
| `POST /api/admin/ban` | admin | 30/min | Body: subject type and id, reason, expiry, void-runs flag. Revokes sessions, voids tickets, logs. |
| `POST /api/admin/runs/{id}/review` | admin | 60/min | Sets verified or rejected with a note. |
| `POST /api/admin/seasons/{id}/freeze` | admin | 5/min | Closes submissions, snapshots the board. |

Admin auth: not a wallet session. A long random token in a server environment variable, compared in constant time, sent as a bearer header from a private admin page; optionally an allow-list of the owner's IPs. If the owner prefers wallet auth for admin, require an allow-listed address **and** a fresh signature (under 5 minutes old) for each change.

The verifier does not use the public API. It connects to Postgres with a role that can read pending runs and write only the verification columns and `run_waves`.

---

## 4. Anti-abuse beyond replay

### 4.1 Checks on every submission (milliseconds, in the function)

1. Ticket exists, belongs to the session's wallet, state is started, not expired, build hash and ruleset match, no run yet for it.
2. Heartbeat chain is complete: every wave from 1 to the last, hashes chain, submit matches the last heartbeat.
3. Server-clock timing per wave: time between heartbeats is at least the claimed sim time divided by the top allowed speed, and at most sim time plus the pause allowance plus slack. This is the Open Hexagon lesson (section 6): only the server's clock can see a slowed game. It needs a ranked rule on speed and pause (see open questions).
4. Ledger arithmetic per row: `supply_before + income - spend == supply_after` (the game's own `Balanced` test, `Ledger.cs:30`), `Debug` income is zero (`GAME_DESIGN.md:82`), row n's `supply_before` equals row n-1's `supply_after`, kills do not exceed what the wave table can spawn, income per source within the bounds the wave table allows, score recomputed from the ledger equals the claim (`GAME_DESIGN.md:490`).
5. Replay hash not seen before in this season and seed.
6. Resumes at most 3 (`GAME_DESIGN.md:493`), counted by the server from ticket re-issues, not from the client.

Fail 1, 2, 5: reject. Fail 3, 4, 6: flag (they can have honest causes, such as a suspended laptop) and send to the verifier.

### 4.2 Rate limits and tickets

- Limits by wallet, by device hash and by IP prefix together. Wallets are free, so a wallet-only limit stops nobody.
- One active ticket per wallet (database constraint), tickets expire (about run length plus pause allowance plus slack; with 100 to 160 minute runs, about 4 hours), a daily ticket cap per wallet and per device.
- A ticket carries the seed, season, ruleset and **build hash**. Keep a `builds` table with active, grace (24 h after a deploy) and retired. A run on a retired build is refused at ticket time, so a deploy cannot strand a run in progress, and the verifier always has the exact build to replay against.
- The build hash the client sends is only a claim (a modified client can send the right hash). It pins which build the verifier uses; it does not prove the client was unmodified. The re-simulation is what catches a modified client, because its inputs will not reproduce its ledger on the clean build.
- Because `nameFilesAsHashes` is off (`WebBuild.cs:123`), keep each build's files under a versioned path or in storage so the verifier can fetch old builds during the grace period.

### 4.3 Sybil resistance

Start from what a second wallet actually buys. Only rank 1 is paid, so extra wallets do not multiply winnings. They buy: more attempts than the daily cap, a fresh start after a ban, and (with a daily seed) a look at the city before the "real" attempt. So the goal is not to stop multi-accounting everywhere; it is to make sure **the one wallet that gets paid belongs to one real person who played the run**.

| Measure | Helps with | Limits |
|---|---|---|
| Manual review of the top N before payout (N = 10 is enough for one prize): re-sim result, watch the replay, device and IP overlap among finalists, shared first funder, wallet age | The only strong measure. | Owner time each season. |
| Live confirmation for the winner: a second run on a fresh server seed at an agreed time, streamed or screen-shared, before payment. Written into the rules up front. | Bots, bought replays, account sharing. | Friction for the winner; needs clear rules. |
| Wallet age and activity, read from a public RPC at sign-in and cached: first transaction at least 30 days before the season, some minimum count. `getSignaturesForAddress` returns up to 1,000 signatures newest first; fewer than 1,000 means the last one is the wallet's first. | Throwaway wallets made today. | Aged wallets can be bought; honest new players fail it. Use it as a **prize-eligibility rule and a flag**, not a wall in front of playing. The public mainnet endpoint is rate-limited and "not for production" (recalled: 100 requests per 10 s per IP); do the lookup once per wallet, from the worker, and cache it. A free-tier RPC provider would need a sign-up. |
| First-funder clustering: the address that first sent SOL to each finalist wallet. | Wallets funded from one source. | Exchange hot wallets fund millions of users; only meaningful for non-exchange funders. Manual judgement. |
| Device fingerprint as a secondary signal (4.4) | Lazy multi-accounting from one browser. | Client-computed, so forgeable. Never a sole reason to ban. |
| Per-device and per-IP-prefix ticket caps | Attempt farming. | VPNs, mobile networks (many honest players share an IP). Keep caps generous and treat hits as flags. |
| Refundable stake | Not wanted; not proposed. | |

One payout per person: state it in the rules, and enforce it in the top-N review with `wallet_devices`, IP prefix overlap and funder overlap. The system should produce that overlap report in the admin export; the decision stays with the owner.

### 4.4 Device fingerprinting without a paid service

- **FingerprintJS open source**: `@fingerprintjs/fingerprintjs` 5.3.0, MIT (v4 was under a Business Source License; v5 returned to MIT per the vendor's blog and the npm record). It hashes canvas, WebGL, audio, fonts, screen, platform and similar. Copies of its README put its accuracy at 40 to 60%, against 99.5% claimed for the paid product, which adds server-side signals. The vendor's own page says only "considerably lower".
- **ThumbmarkJS**: 1.13.0, MIT. Same idea, similar caveats.
- **Hand-rolled**: canvas hash, WebGL vendor/renderer (`WEBGL_debug_renderer_info`), audio context hash, screen and DPR, timezone, languages, hardware concurrency. The game already has a WebGL context, so the GPU string costs nothing.
- Accuracy in practice: identical phones of one model collide; browser updates and privacy modes (Safari, Brave, Firefox resist-fingerprinting) change or randomise the value; a hostile client can send any value. So: store an HMAC of it, use it to **link** wallets for review, never to identify a person or auto-ban.
- Harder-to-forge server-side signals to store alongside: IP prefix hash, user-agent hash, and the TLS fingerprint header if the host exposes one (Vercel has offered a JA4 digest header; not checked today).
- Privacy duties to raise with a professional: in the EU and UK, reading device characteristics to build an identifier falls under ePrivacy Article 5(3) (EDPB Guidelines 2/2023, final version adopted 7 October 2024), so it needs consent unless strictly necessary for a service the user asked for. Whether anti-fraud for an opt-in prize contest counts is arguable, and regulators differ (the UK ICO's draft guidance leans towards security uses being exempt; that is a secondary summary). Practical answer: ranked is opt-in, so ask at ranked sign-in with a plain sentence and a tick box, say so in the privacy notice, keep only the keyed hash, and delete it 90 days after the season. Wallet addresses and IP hashes are personal data under GDPR as well.

### 4.5 Bot and scripted-input detection: what is and is not possible

- With a deterministic replay, any legal input sequence verifies. The server cannot tell a person from a program that sends human-looking inputs through the real client. The repo itself drives the game over the DevTools protocol (`Docs/browser-driver-cdp.mjs`, `Tools/web/cold.mjs`), and the build ships an autopilot.
- The stock autopilot is tuned to play like a careful human and die around wave 10 to 15 (target: median death in wave 12, `Docs/BALANCE_HARD.md:159, 315`). So a script that switches it on would post a believable mid-table run, not an obviously impossible one. Whether it could reach rank 1 depends on how far real players get; a purpose-built bot could do better.
- Tool assistance (slow motion, pause-and-plan, save-state retries) is the more likely cheat for a strategy game. Server-clock timing per wave, a pause budget, and server-counted resumes cover most of it.
- Useful heuristics, all as flags: commands per minute and their timing spread, reaction time to announced pushes, identical or near-identical command streams across wallets, play around the clock from one wallet, inputs that never miss.
- For ranked, strip or disable in the client: the `?probe` object (`Probe.cs:17`), `Game.autopilot`, debug grants. This does not stop a modified client, but it removes one-line cheats from the console, and the verifier rejects their effects anyway (a `Debug` ledger row, or inputs that do not reproduce the ledger).
- The honest summary for the owner: automated checks decide who is **on the board**; a person decides who is **paid**.

---

## 5. Legal and tax flags (not legal advice; questions for a professional)

1. **Contest of skill, sweepstakes or gambling?** In most US states the test is whether skill is the dominant factor; a few use a stricter "material element of chance" test. Entry here is free, which removes "consideration", but does any step cost money (a wallet with a minimum balance, a token to hold)? Does the game's random content (twists, drafts, crates) matter to the result, and does a shared daily seed settle that? Which states or countries must be excluded?
2. **Who may enter.** Minimum age (18, or the local age of majority); how is it confirmed for the winner; excluded countries; is the owner's own country one where a public prize contest needs registration, a bond or official rules (some US states do above set prize values; several EU countries regulate prize competitions)?
3. **Official rules.** Needed before launch: sponsor identity, dates, how to enter, how the winner is chosen, verification and disqualification rights (including the live confirmation run and the one-prize-per-person rule), the prize and its value, what happens on a tie, a cheating finding after payment, or a void season.
4. **Paying in crypto.** Is the prize stated in SOL or in a currency amount paid in SOL at a given time? Who bears price movement between season end and payment? Does paying prizes in crypto make the owner a money transmitter or virtual-asset service anywhere relevant (likely not for paying one's own prize, but ask)?
5. **Tax.** In the US a prize is income to the winner; the sponsor's Form 1099-MISC threshold for prizes rose from $600 to $2,000 for payments after 31 December 2025 (proposed regulations May 2026; aggregation across a year still applies). That implies collecting a W-9 (or W-8BEN from non-US winners, with possible 30% withholding) before paying. How is the prize valued when paid in SOL? What are the owner's own tax consequences of disposing of SOL to pay it? Other countries differ.
6. **Sanctions.** OFAC lists digital currency addresses on the SDN list and says the listings are not exhaustive; US persons may not transact with blocked persons, and liability does not depend on intent. Should the winner's address and identity be screened before payment, and should sanctioned countries be blocked from ranked? A wallet address alone does not identify a person, which argues for collecting the winner's name and country at payout.
7. **Privacy.** A privacy notice covering wallet address, IP-derived data, device fingerprint, replays; lawful basis and consent for fingerprinting (4.4); retention; public display of addresses on the board; data requests. Does GDPR, UK GDPR or CCPA apply given where players are?
8. **Terms of service.** Licence to use submitted replays, right to ban and to void runs, no warranty on uptime during a season, governing law, dispute process.
9. **Platform terms.** Vercel Hobby is non-commercial only. Wallet in-app browsers and app stores are not involved in the payment, but check wallet brand guidelines before using their logos on the sign-in screen.
10. **If a token is ever tied to the game**, almost every answer above changes. Ask before linking the two.

---

## 6. What comparable games do

I did not find a credible, detailed write-up from a browser game that pays a leaderboard prize in crypto. What I found, nearest first:

| Case | What they do | Lesson for this project |
|---|---|---|
| Prize-based mobile puzzle game, developer write-up (dev.to, 2026) | Server issues a one-time run with a fresh seed, a rules version and a 15-minute expiry. The client submits tick-stamped inputs and a hash, never a score that counts. The server replays the inputs in its own copy of the game logic and that result awards prizes. Flagged runs are held for review. | The same shape as proposed here. The author names determinism between client and server code as the main risk ("test aggressively") and says integrity checks cannot prove the player earned the points. |
| Open Hexagon (Vittorio Romeo, 2021) | Uploads a replay (inputs, seed, level) and the server re-runs it. The client says "run started" and the server times the run with its own clock, because a slowed game leaves no trace in a replay. Visual settings were folded into the random stream so changing them breaks the replay. | Server-clock timing per run is necessary even with perfect replay. The developer says it is "not perfect". |
| Trackmania (2021 scandal; Nadeo's audit) | Replay files contain all inputs. A community developer re-ran old replays and found input patterns typical of slow-motion play; Nadeo then ran detection over more than 400,000 records and said most cheated ones came from about 10 logins. | Valid replays can still be tool-assisted. Input analysis and public replays caught what validation passed. Keep replays and consider publishing the top ones. |
| Atari Asteroids on Base (2024, prize: a $1,000 gift card) | A third-party developer said his team changed the leaderboard without playing, because the score was sent at the end of the game through an API call. | Exactly the failure a score-only endpoint invites. |
| Browser game backend audit (blog, cited in search results) | The backend trusted client data, including a device id kept in `localStorage` to limit accounts per device. | A client-stored device id is not a control. |
| Skill-game cash platforms (Skillz v. Papaya, verdict April 2026) | Litigation over undisclosed bots in "skill-based" cash tournaments. I found nothing public on how Skillz's own anti-cheat works. | "Fair and skill-based" is a claim that gets tested in court; do not seed the board with bots or house accounts without saying so. |
| Web3 games in general (MapleStory N banned over 6,000 accounts for botting; Pixels; Guild of Guardians reworked its leaderboard rewards after exploit complaints) | Mass bans, reward redesign, vendor anti-bot tools. | Where rewards reach many ranks, bots farm them. Paying only rank 1 after a manual review avoids most of that. |

---

## 7. What I could not verify

- Solana's own docs pages (messages and auth; cluster rate limits) returned HTTP 429. Statements from them come from search snippets or memory and are marked.
- Whether Solflare and Backpack implement `solana:signIn` today. Backpack's exact browse link path.
- Ledger message signing through Phantom, Solflare or Backpack today.
- Vercel's written definition of "commercial usage" (the section did not render); the Terms of Service sentence and the fair-use summary were read. Pro's included function allowances. Whether Vercel's firewall rate-limit rule is available on Hobby.
- Neon Free storage per project (pricing page read today says 1 GB; an older docs page says 0.5 GB).
- Fly's "$5 of usage each month" free plan (reported by the pricing page fetch; confirm in the dashboard terms). Fly per-second rates (table did not load; hourly figures are the monthly price divided by 720).
- Render cron job minimum charge. Upstash fixed-plan command limits.
- Hetzner's current prices and whether new accounts can create the small plans.
- GitHub Actions runner sizes, the 60-day schedule rule and the exact current wording of the "serverless" restriction (older wording and a docs source file were found).
- Headless simulation speed. No `sim/real` figure is recorded in the repo's docs or text files; the 30 to 300 s per run is the task's assumption.
- Whether the WebGL build runs acceptably inside the wallet apps' in-app browsers on phones. Nothing was run.
- Whether a native Linux headless build reproduces the browser build's results. Nothing was built; the concern rests on Unity's statement about WebAssembly and on general floating-point practice.
- FingerprintJS's accuracy figure comes from copies of its README, not a page I read on the vendor's site.
- Everything in section 5.

---

## 8. Sources

Wallet sign-in
- Phantom SIWS spec: https://github.com/phantom/sign-in-with-solana
- Phantom, signing a message and SIWS validation: https://docs.phantom.com/developer-powertools/signing-a-message
- Phantom deeplinks: https://docs.phantom.com/phantom-deeplinks/deeplinks-ios-and-android , browse: https://docs.phantom.com/phantom-deeplinks/other-methods/browse , signMessage: https://docs.phantom.com/phantom-deeplinks/provider-methods/signmessage
- Solflare deeplinks: https://docs.solflare.com/solflare/technical/deeplinks , browse: https://docs.solflare.com/solflare/technical/deeplinks/other-methods/browse
- Backpack deeplinks: https://docs.backpack.app/deeplinks/provider-methods/connect , https://docs.backpack.app/deeplinks/other-methods/browse
- Solana Mobile, MWA on the web: https://docs.solanamobile.com/get-started/web/installation
- Solana docs (not opened, 429): https://solana.com/docs/frontend/messages-and-auth
- Wallet Standard: https://github.com/solana-labs/wallet-standard , Phantom's page: https://docs.phantom.com/developer-powertools/wallet-standard
- npm registry (versions and licences read 2026-12-09): https://registry.npmjs.org/

Hosting
- Vercel function limits: https://vercel.com/docs/functions/limitations
- Vercel Hobby plan: https://vercel.com/docs/plans/hobby
- Vercel fair use: https://vercel.com/docs/limits/fair-use-guidelines
- Vercel terms: https://vercel.com/legal/terms
- Vercel pricing: https://vercel.com/pricing
- Neon pricing: https://neon.com/pricing
- Supabase pricing: https://supabase.com/pricing
- Upstash Redis pricing: https://upstash.com/pricing/redis
- Fly.io pricing: https://docs.fly.io/about/pricing , CPU quotas: https://docs.fly.io/machines/cpu-performance
- Render pricing: https://render.com/pricing
- Railway pricing: https://railway.com/pricing
- GitHub Actions billing: https://docs.github.com/en/billing/concepts/product-billing/github-actions , 2026 changes: https://resources.github.com/actions/2026-pricing-changes-for-github-actions/ , terms: https://docs.github.com/en/site-policy/github-terms/github-terms-for-additional-products-and-features
- Hetzner price adjustment: https://docs.hetzner.com/general/infrastructure-and-availability/price-adjustment/
- Cloudflare R2 pricing: https://developers.cloudflare.com/r2/pricing/
- Chromium SwiftShader note: https://chromium.googlesource.com/chromium/src/+/798e59c5275d4131797e8ea2e96e6c6000256b58/docs/gpu/swiftshader.md
- Unity issue on WebAssembly physics consistency: https://issuetracker.unity.com/issues/17548/physics-behave-differently-between-windows-and-macos-platforms

Fingerprinting and privacy
- FingerprintJS v5 MIT: https://fingerprint.com/blog/fingerprintjs-version-5-0-mit-license/ , accuracy: https://fingerprint.com/blog/fingerprintjs-fingerprint-pro-device-identification-accuracy-explained/
- EDPB Guidelines 2/2023: https://www.edpb.europa.eu/system/files/2024-10/edpb_guidelines_202302_technical_scope_art_53_eprivacydirective_v2_en_0.pdf
- ICO position, summary: https://privacymatters.dlapiper.com/2025/01/googles-u-turn-on-device-fingerprinting-icos-response-and-subsequent-guidance/
- Helius, getSignaturesForAddress: https://www.helius.dev/docs/rpc/guides/getsignaturesforaddress

Legal and tax
- 1099 threshold: https://www.bakerlaw.com/insights/congratulations-promotion-sponsors-youve-won-less-prize-paperwork/ , https://taxnews.ey.com/news/2026-1065
- OFAC virtual currency FAQs: https://ofac.treasury.gov/faqs/topic/1626 , guidance: https://ofac.treasury.gov/media/913571/download
- Skill versus chance: https://www.thompsoncoburn.com/insights/is-it-a-game-of-chance-or-a-game-of-skill/ , https://ktslaw.com/-/media/2019/advertising-law-guidessweepstakes--skill-contests012019final.pdf

Comparable games
- Prize game server validation: https://dev.to/gowtham_r_2002/dont-trust-the-score-building-server-authoritative-validation-for-a-prize-based-mobile-game-246i
- Open Hexagon: https://vittorioromeo.info/index/blog/oh_secure_leaderboards.html (read via https://gigazine.net/gsc_news/en/20211110-open-hexagon-against-cheet )
- Trackmania: https://www.pcgamer.com/trackmania-dev-analyses-15-years-worth-of-records-to-root-out-the-cheaters , https://www.pcgamer.com/cheating-allegations-catch-up-with-some-of-trackmanias-fastest-drivers
- Atari Asteroids on Base: https://cointelegraph.com/news/developer-hacked-atari-asteroids-blockchain-game-to-prove-a-point
- Skillz v. Papaya: https://perkinscoie.com/insights/update/skillz-v-papaya-gaming-record-lanham-act-verdict-puts-bots-matchmaking-and-skill
- MapleStory N bans: https://blockworks.co/news/maplestory-accounts-ban-bots
- Browser game backend audit: https://shmulc.substack.com/p/how-many-exploits-does-it-take-to
