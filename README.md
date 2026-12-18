# Chaos

A cross-platform app (.NET MAUI: iOS, Android, macOS via Mac Catalyst, Windows, plus a native Apple TV app and a web
version that runs in the browser: **https://kosmidiselias.github.io/ThreeBody/**) that
simulates chaos, starting with the gravitational three-body problem, and makes it visible. By kosmilab.

![Lagrange triangle breaking up: the faint shadows have scattered and the chart shows exponential growth](docs/lagrange.png)

## What it shows

Next to the main system the app runs **shadows**: copies whose first star starts a tiny distance ε (default 10⁻⁸)
away. They are drawn as faint dots and trails.

* In a **regular** system (figure-eight, Sun–Earth–Moon) the shadows stay on top of the main stars.
* In a **chaotic** one (Pythagorean problem, random triples) or an **unstable periodic orbit** (Lagrange triangle,
  Šuvakov–Dmitrašinović butterflies and moths) the gap grows exponentially, ×e every Lyapunov time, until the
  shadows fly off on their own paths.
* The **spacecraft** between Earth and the Moon and **Hyperion's tumble** are chaos in the real Solar System; the
  **double pendulum** is the same physics on a desk, and **a star in a galaxy** (Hénon–Heiles) shows regular and
  chaotic orbits at the same energy. The **asteroid in the 3:1 Kirkwood gap** shows why the asteroid belt has gaps:
  its chaotic orbit stretches until it crosses Mars's.
* The **stadium billiard** is chaos with no forces at all, a ball bouncing on a stadium-shaped table, and
  **Lorenz-96** is Lorenz's toy atmosphere, which shows why weather forecasts stop at about two weeks.
* The **Lorenz attractor** is there for comparison: chaos that is not gravity. Its shadows separate just as fast, but
  they stay on the attractor's two wings (see below). **Rössler's attractor**, **Chua's circuit** and **Ueda's driven
  spring** are three more attractors, from chemistry-inspired equations, electronics and mechanics.

The chart (bottom right) plots the shadows' separation on a log scale. Exponential growth is a straight line,
and its slope matches the dashed line e^{λt}. Prediction counts as **lost** when the gap reaches 10 % of the
system's size. The heads-up display shows the time, the **Lyapunov exponent λ** (estimated with Benettin's method
on a separate, continually renormalised twin), the separation, the time prediction was lost, and the energy drift.

Predictability horizons measured from a 10⁻⁸ start (see `ThreeBody.Tests`):

| System | Behaviour | Prediction lost at |
|---|---|---|
| Random triple | chaotic | t ≈ 18 |
| Lagrange triangle (elliptic, e = 0.5) | unstable | t ≈ 27 |
| Pythagorean (3-4-5) | chaotic, the mass-3 star escapes at t ≈ 65 | t ≈ 62 |
| Butterfly I | unstable periodic | t ≈ 181 |
| Spacecraft, Earth and Moon (Arenstorf orbit) | unstable periodic | 150 days (2 orbits) |
| Hyperion's tumble | chaotic spin | 570 days (Lyapunov time ≈ 30 days) |
| Star in a galaxy (Hénon–Heiles, E = 1/8) | chaotic | t ≈ 517 |
| Asteroid in the 3:1 Kirkwood gap | chaotic, slow (λ ≈ 0.12 per 1,000 years) | not within 200,000 years; crosses Mars's orbit after 12,390 years |
| Stadium billiard (comparison) | chaotic | t ≈ 41 (about 20 bounces) |
| Lorenz-96 weather (K = 40, F = 8) | chaotic, dissipative | 34.5 days (6.9 units) |
| Double pendulum | chaotic | 24 s |
| Driven spring (Ueda, comparison) | chaotic, dissipative | t ≈ 254 |
| Chua's circuit (comparison) | chaotic, dissipative | t ≈ 60 |
| Rössler attractor (comparison) | chaotic, dissipative | t ≈ 290 |
| Lorenz attractor (comparison) | chaotic, dissipative | t ≈ 35 |
| Figure-eight, Sun–Earth–Moon | regular | still predictable |

## Scenarios

Figure-eight (Chenciner–Montgomery), Lagrange triangle (on elliptic orbits; no system moves on circles), Pythagorean problem (Burrau), the Šuvakov–Dmitrašinović orbits
Butterfly I, Moth I, Yin-yang Ia, Dragonfly and Goggles, the real Sun, Earth and Moon, a spacecraft between Earth and
the Moon, Hyperion's chaotic spin, an asteroid in the 3:1 Kirkwood gap, a star in a galaxy, random bound triples
(Restart gives a new one), and, for comparison, a stadium billiard, a double pendulum, Ueda's driven spring, Chua's
circuit, the Rössler and Lorenz attractors, and Lorenz-96 weather.

Everything on screen is the real Newtonian solution (in 3D; the view looks down on the orbital plane), not an
animation, and no value is rounded or invented:

* **Sun, Earth and Moon** start from NASA JPL Horizons state vectors at J2000.0 (DE441, ecliptic J2000) with JPL's GM
  values, all copied unrounded into `ThreeBody.Core/SolarSystem.cs`. Units: au, solar masses and τ = 1/√(GM☉) ≈ 58.13 days
  (so G = 1); readouts show days, years and km. `SolarSystemTests` compare the simulation with JPL: after 10 years the
  Earth–Moon distance agrees to under 1 km. Earth itself drifts (6,700 km after a year, 60,000 km after ten) because
  the other planets are left out. Perihelion and aphelion (0.9833 / 1.0167 au), the Moon's 357,000–406,000 km range and
  its 5° tilt all come out of the integration.
* The **figure-eight** and the **Šuvakov–Dmitrašinović** orbits are published to 8 and 6 digits, which closes them only
  to ~10⁻⁷ and ~10⁻³. They were refined by Newton shooting (find the velocities and period T with state(T) = state(0)),
  changing the published numbers only within their rounding; they now close to 10⁻¹⁰ or better (see `Scenarios.cs`
  and the tests).
* Lagrange's triangle and Burrau's Pythagorean problem have exact starting values.
* The **spacecraft** solves the circular restricted three-body problem in the frame turning with Earth and the Moon
  (`RestrictedThreeBody.cs`), with μ = GM_Moon/(GM_Earth + GM_Moon) from DE441 and the Moon's mean distance 384,399 km.
  It flies Arenstorf's periodic orbit (1963; the 30-digit values of Hairer, Nørsett & Wanner), re-solved for today's μ
  by Newton's method using the orbit's mirror symmetry while stepping μ over from Arenstorf's value; the same procedure
  reproduces his numbers to 3·10⁻¹⁴, and the new orbit closes to 8·10⁻¹⁰ (period 74.11 days). Jacobi's constant is
  the conserved quantity, Earth, the Moon and L1–L5 are drawn to scale.
* **Hyperion** uses the planar spin–orbit model of Wisdom, Peale & Mignard (1984), θ̈ = −(ω₀²/2r³) sin 2(θ − f), with
  JPL's mean orbit (a = 1,481,009 km, e = 0.1230061, 21.2766 days), Kepler's equation solved at every step, and
  ω₀² = 3(B − A)/C from the Cassini-based moments of inertia of Harbison, Thomas & Nicholson (2011). The app measures
  chaos for starting spins of about 0.7–2.5 turns per orbit and a Lyapunov time of about 30 days.
* The **double pendulum** (`DoublePendulum.cs`): 1 kg bobs, 1 m rods, standard gravity 9.80665 m/s², released with
  both arms horizontal, in real time. Tests check the small-swing normal modes, ω² = (g/l)(2 ∓ √2), and energy.
* The **star in a galaxy** uses Hénon & Heiles' potential (1964), V = ½(x² + y²) + x²y − y³/3, at their energy 1/8,
  starting on their surface of section in the chaotic region (λ ≈ 0.06; at y = 0.3 the same energy is regular). The
  curve the star cannot cross is computed from its energy; the dashed triangle joins the three escape saddles (V = 1/6).
* The **Kirkwood-gap asteroid** (`KirkwoodGap.cs`) is Wisdom's planar elliptic restricted three-body problem: the Sun
  and Jupiter on Jupiter's J2000 mean orbit (JPL's approximate planetary elements), Jupiter's mass from the DE440
  GM of the Jupiter system, and a massless asteroid at a = 0.481 a_J, e = 0.05 (the example of Lecar et al. 2001).
  Out of 48 starting angles the app uses one that is chaotic over 500,000 years (λ ≈ 0.12 per 1,000 years) and whose
  perihelion first comes inside Mars's aphelion after 12,390 years. It runs at a tolerance of 10⁻⁹, checked to give
  the same eccentricity history as 10⁻¹² over 30,000 years, so about 400 years pass each second.
* The **stadium billiard** (`StadiumBilliard.cs`, Bunimovich 1979) is solved exactly: straight lines between bounces,
  each bounce found by solving for where the line meets the wall. A = R = 1, starting at (0.5, 0.3) at 40°;
  λ ≈ 0.43 per unit time (0.93 per bounce), and on a round table, as a check, λ ≈ 0.
* **Lorenz-96** (`Lorenz96.cs`): dX_k/dt = (X_{k+1} − X_{k−2})X_{k−1} − X_k + F with K = 40 and F = 8, one time unit
  = 5 days (Lorenz & Emanuel 1998), starting from the calm state X = F with one place nudged by 0.01. The app
  measures λ = 1.69 per unit (errors double every 2.05 days), matching Karimi & Paul (2010), and a climate
  spread of 3.64, from which the 10 % prediction threshold is taken.
* **Rössler** (1976): a = b = 0.2, c = 5.7. The app measures ⟨x⟩ = 0.177 on the attractor, so the mean divergence
  a − c + ⟨x⟩ = −5.323 matches the sum of Sprott's Lyapunov exponents (0.0714 + 0 − 5.3943); its own λ is 0.070.
* **Chua's circuit**: the dimensionless equations and the values {α, β, m₀, m₁} = {9, 14 2/7, −1/7, 2/7} of Chua,
  Komuro & Matsumoto (1986), read from the paper. λ ≈ 0.33.
* **Ueda's driven spring**, ẍ + kẋ + x³ = B cos t with k = 0.05, B = 7.5, the values usually used for Ueda's
  attractor; the app measures λ ≈ 0.10 and phase-space area shrinking at −k.
* The **Lorenz system** uses Lorenz's own equations, parameters (σ = 10, ρ = 28, β = 8/3) and starting point (0, 1, 0)
  from his 1963 paper (see below).
* Even the intro's stars move along the integrated figure-eight in true time; only the camera zoom and the fades are
  animation.

## Controls

* **Scenario button**: pick a system. **Restart**: run it again (a new random triple, if that is selected).
* **Play/pause**, **slower/faster** (on phones the speed is in Settings).
* **Settings**: number of shadows (0–24), ε (10⁻¹⁴…10⁻²), speed, trail length, integrator, chart, shadow trails, music and language.
* On the canvas: drag to pan, pinch or scroll-wheel to zoom, tap a body to follow it (the other paths are then drawn as seen from it), double-tap to reset the view.
  A star that leaves the view gets an arrow at the screen edge.

## Lorenz comparison

Chaos was first found in the three-body problem (Poincaré, around 1890). Lorenz found it again in 1963 in a model of
convection, dx/dt = σ(y − x), dy/dt = x(ρ − z) − y, dz/dt = xy − βz (`ThreeBody.Core/LorenzSystem.cs`). The app runs
it through the same experiment (shadows, separation chart, Benettin λ), so the two kinds of chaos can be compared
directly:

| | Three-body | Lorenz |
|---|---|---|
| Conserved | energy and phase-space volume (Liouville) | nothing: phase-space volume shrinks ×e every 0.073 time units (divergence −(σ + 1 + β)) |
| Long run | no attractor: orbits wander, a star can escape | every path is drawn onto the same strange attractor |
| Shadows after divergence | fly off on their own paths | scattered over the two wings, never leaving |
| λ | 0.5–0.7 for the chaotic triples (finite-time) | ≈ 0.91 (the app measures ~0.88 by t = 500) |
| HUD accuracy line | energy drift | phase-space contraction rate (no energy to check) |

The dot is the state of the whole fluid, not a body, drawn side-on (x across, z up). It always uses Dormand–Prince:
the symplectic integrator is made for systems that conserve energy. Its size for framing and the 10 % threshold is a
round 25 (|x| reaches ~19, z runs ~3–46). The Butterfly I orbit is named for its shape, not for Lorenz's butterfly
effect. `ThreeBody.Core` now has a small base class, `DynamicalSystem`, that both `NBodySystem` and `LorenzSystem`
derive from; `Scenario.CreateBodies()` gives the N-body system and `Scenarios.Gravitational` leaves Lorenz out.

## Physics

* Newtonian gravity in 3D, G = 1, centre-of-mass frame (`ThreeBody.Core/NBodySystem.cs`). The dimensionless systems
  stay in a plane (z = 0 exactly); the Sun, Earth and Moon use the third dimension.
* **Adaptive Dormand–Prince 5(4)** (default) with rtol 10⁻¹², atol 10⁻¹⁴. It gets through the Pythagorean
  problem's close encounters (down to ~4·10⁻⁴) with a relative energy error around 10⁻⁹. At 10⁻¹⁰ the outcome
  changes, which is itself a lesson in chaos.
* **Yoshida 4th-order symplectic**, fixed step 10⁻³: fast, with excellent energy behaviour on smooth orbits but poor
  accuracy at close encounters. Switch to it and compare.
* The only conventions are the shadow offset ε, the 10 % "prediction lost" threshold and the finite-time
  Lyapunov estimate (it converges slowly: the figure-eight's λ creeps towards 0 like ln t / t).
* At most 4000 steps per system per frame. During a violent close encounter time slows down ("slow motion"
  in the display) instead of the app freezing.

## Projects

| Project | What |
|---|---|
| `ThreeBody.Core` | Physics: N-body and Lorenz systems, integrators, scenarios, chaos experiment, Lyapunov estimator, translations (plain `net10.0`) |
| `ThreeBody.Rendering` | SkiaSharp drawing shared by all the apps: scene, camera, kosmilab intro (`IntroRenderer`) |
| `ThreeBody` | MAUI app (iOS, Android, Mac Catalyst, Windows) |
| `ThreeBody.TvOS` | Apple TV app (plain .NET for tvOS + SkiaSharp; not in the solution) |
| `ThreeBody.Web` | Web app: Blazor WebAssembly + SkiaSharp, the same physics running in the browser (needs the `wasm-tools` workload; not in the solution) |
| `ThreeBody.Tests` | xUnit: conservation laws, periodic-orbit returns, Pythagorean escape, chaos/regularity, Lorenz attractor and λ |

## Math pages and music

The ∑ button opens a page for the current system: Newton's equations, the theory and sources behind that system
(each page ends with its sources as links: DOIs checked against Crossref, `ThreeBody.Core/ScenarioSources.cs`),
the exact starting values used (round-trip precision), its energy and angular momentum, and for the Sun–Earth–Moon the
Kepler orbits computed from JPL's data (`ThreeBody.Core/ScenarioMath.cs`).

The background music is the real Solar System from 1 January 2000 played as Kepler's music of the spheres
(*Harmonices Mundi*, 1619): every planet sings a pitch proportional to its angular speed around the Sun (JPL Keplerian
elements, Kepler's equation solved at every sample), and a bell rings at each perihelion. It is shaped to relax,
following music-physiology research: 10-second swells (0.1 Hz, about 6 a minute; Bernardi et al., *Circulation* 2009),
slow change (one Earth year lasts 3 minutes), a low register, soft timbre and a consonant just-intonation floor, tuned
to A = 432 Hz (weak evidence, used only as the reference pitch); no binaural beats (mixed evidence, headphones only).
Sources are listed in `tools/MusicGen/Program.cs`. `tools/make-music.sh` regenerates it with `tools/MusicGen`. Settings › Music of the spheres turns it off; on
iPhone it follows the silent switch.

## About page and readings

Settings › About explains every reading and setting, where the math comes from, and has a support
button that opens this repository's GitHub issues. Each system's description is at the top of its ∑ page (and under
its name on tablets and the TV). The ⓘ button shows or hides all the readings at the top (remembered
between launches).

## Languages

The app is in English, French, Greek, German, Spanish and Chinese (simplified): the readings, Settings, About, the
system names and descriptions, the chart and map labels, and the Apple TV overlay. The ∑ math pages stay in English
(each translated page says so). Settings › Language picks one, or "Same as the device" follows the phone's language
(on iPhone, including a language set for this app alone in iOS Settings); the TV follows its own language. Choosing
a language also switches numbers to its style (a decimal comma in French, Greek, German and Spanish).

The texts are in `ThreeBody.Core/Localization/Strings.<code>.cs`, one table per language with the same keys. Tests
check that every language has every key with the same `{0}` placeholders, that every system has a name and
description in each, and that every text the code asks for exists. Chinese text drawn with SkiaSharp (chart, map
labels, TV overlay) goes through `SkiaText`, which picks a system font for characters the main font lacks.

## Splash and intro

The launch image (`ThreeBody/Resources/Splash/splash.svg`, written by `python3 tools/make_splash.py`) shows the
figure-eight with its three stars and the *kosmilab* signature (`art/signature.svg`: the outlines from ShadowBox).
The animated intro (`IntroRenderer`, about 4 s, tap or press a remote button to skip) follows it on every platform.
The Apple TV icon layers and Top Shelf images are made by `dotnet run --project tools/ArtGen`.

## Apple TV

Siri Remote: swipe or press left/right to change system, up/down for speed, click to restart (a new random triple),
play/pause to pause, hold play/pause to turn the music on or off (remembered). The screen saver is off while the app runs.

## Web

`ThreeBody.Web` runs the same physics and drawing as the phone app in the browser, compiled to WebAssembly: every
system, the readings, Settings (kept in the browser's local storage), the ∑ math pages with their sources, About and
all six languages. Skia draws with WebGL where the browser has it and on the processor otherwise. Mouse or touch
drags and pinches the view, the wheel zooms, a double click or tap recentres; keys: space pauses, R restarts,
← → change system, ↑ ↓ change speed, Esc closes a page. Music starts after the first click (browsers block sound
until then).

```bash
dotnet run --project ThreeBody.Web
```

```bash
tools/publish-web.sh /ThreeBody/
```

```bash
tools/deploy-pages.sh
```

`dotnet run` serves a debug build at http://localhost:5009. `publish-web.sh` makes the static site in `artifacts/web`
(compiled ahead of time, about 12 minutes); its argument is the address path it will be served from, `/ThreeBody/`
for a GitHub Pages project site. It adds `.nojekyll` so Pages serves the `_framework` folder.
`deploy-pages.sh` puts that site on the `gh-pages` branch as a single commit (replaced each time), which GitHub Pages
serves at https://kosmidiselias.github.io/ThreeBody/. Add `?stats` to the
address to log each frame's cost in the browser console, `?cpu` to skip WebGL.

The music, OpenSans fonts and icons are copied from the MAUI app at build time. Chinese text uses a subset of Noto
Sans CJK SC (the characters the app needs, 0.6 MB), made by `tools/subset-cjk-font.py`: run it again after adding
Chinese text with new characters (a test says when). Licences: `ThreeBody.Web/wwwroot/fonts/LICENSES.txt`.

## Install on devices

```bash
tools/build-ios.sh
```

```bash
tools/sign-install.sh
```

```bash
tools/install-tv.sh
```

`build-ios.sh` builds an unsigned .ipa. `sign-install.sh` signs it with your Apple Development certificate and installs it
on the plugged-in iPhone (`com.kosmilab.threebody`). `install-tv.sh` builds, signs and installs on the paired Apple TV
(`com.kosmilab.threebody.tv`). Both scripts are adapted from ShadowBox.

## Build and run

```bash
dotnet test ThreeBody.Tests
```

```bash
dotnet build ThreeBody/ThreeBody.csproj -f net10.0-maccatalyst -t:Run
```

```bash
dotnet build ThreeBody/ThreeBody.csproj -f net10.0-ios -p:RuntimeIdentifier=iossimulator-x64
```

```bash
dotnet build ThreeBody/ThreeBody.csproj -f net10.0-android -t:Install
```

On an Intel Mac use `iossimulator-x64`; on Apple silicon use `iossimulator-arm64`. Device builds (`-r ios-arm64`) sign
with "Apple Development" automatically. Windows (`net10.0-windows10.0.19041.0`) is added when building on Windows.

### Debug hooks

DEBUG builds read `THREEBODY_*` environment variables (iOS simulator: `SIMCTL_CHILD_THREEBODY_*`):
`SCENARIO=<id>` (figure8, lagrange, pythagorean, butterfly, moth, yinyang, dragonfly, goggles, sunearthmoon, random, lorenz),
`SEED=<n>`, `SPEED=<x>`, `SKIP=<t>` (run ahead to time t), `SETTINGS=1`, `PAUSED=1`, `NO_INTRO=1`,
`LANG=<code>` (en, fr, el, de, es, zh), `CAPTURE=<seconds>` (save a page screenshot to the cache folder; the snapshot is blank on Mac Catalyst).
