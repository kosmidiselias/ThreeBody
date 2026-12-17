# Three-Body Chaos

A cross-platform app (.NET MAUI: iOS, Android, macOS via Mac Catalyst, Windows, plus a native Apple TV app) that
simulates the gravitational three-body problem and makes its chaos visible. By kosmilab.

![Lagrange triangle breaking up: the faint shadows have scattered and the chart shows exponential growth](docs/lagrange.png)

## What it shows

Next to the main system the app runs **shadows**: copies whose first star starts a tiny distance ε (default 10⁻⁸)
away. They are drawn as faint dots and trails.

* In a **regular** system (figure-eight, star–planet–moon) the shadows stay on top of the main stars.
* In a **chaotic** one (Pythagorean problem, random triples) or an **unstable periodic orbit** (Lagrange triangle,
  Šuvakov–Dmitrašinović butterflies and moths) the gap grows exponentially, ×e every Lyapunov time, until the
  shadows fly off on their own paths.

The chart (bottom right) plots the shadows' separation on a log scale. Exponential growth is a straight line,
and its slope matches the dashed line e^{λt}. Prediction counts as **lost** when the gap reaches 10 % of the
system's size. The heads-up display shows the time, the **Lyapunov exponent λ** (estimated with Benettin's method
on a separate, continually renormalised twin), the separation, the time prediction was lost, and the energy drift.

Predictability horizons measured from a 10⁻⁸ start (see `ThreeBody.Tests`):

| System | Behaviour | Prediction lost at |
|---|---|---|
| Random triple | chaotic | t ≈ 18 |
| Lagrange triangle | unstable | t ≈ 33 |
| Pythagorean (3-4-5) | chaotic, the mass-3 star escapes at t ≈ 65 | t ≈ 62 |
| Butterfly I | unstable periodic | t ≈ 181 |
| Figure-eight, star–planet–moon | regular | still predictable |

## Scenarios

Figure-eight (Chenciner–Montgomery), Lagrange triangle, Pythagorean problem (Burrau), the Šuvakov–Dmitrašinović orbits
Butterfly I, Moth I, Yin-yang Ia, Dragonfly and Goggles, a hierarchical star–planet–moon system, and random bound
triples (Restart gives a new one).

Everything on screen is the real Newtonian solution, not an animation. The initial conditions are the published
ones. The Šuvakov–Dmitrašinović velocities are printed to 6 digits, which closes their orbits only to ~10⁻³, so they
were refined by Newton shooting (find p₁, p₂, T with state(T) = state(0)). The refined values differ from the
paper's by at most 5·10⁻⁷, inside its rounding, and the orbits now close to ~10⁻¹⁰ (see `Scenarios.cs` and the
tests). Even the intro's stars move along the integrated figure-eight in true time; only the camera zoom and the
fades are animation.

## Controls

* **Scenario button**: pick a system. **Restart**: run it again (a new random triple, if that is selected).
* **Play/pause**, **slower/faster** (on phones the speed is in Settings).
* **Settings**: number of shadows (0–24), ε (10⁻¹⁴…10⁻²), speed, trail length, integrator, chart and shadow trails.
* On the canvas: drag to pan, pinch or scroll-wheel to zoom, tap a star to follow it, double-tap to reset the view.
  A star that leaves the view gets an arrow at the screen edge.

## Physics

* Planar Newtonian gravity, G = 1, centre-of-mass frame (`ThreeBody.Core/NBodySystem.cs`).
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
| `ThreeBody.Core` | Physics: system, integrators, scenarios, chaos experiment, Lyapunov estimator (plain `net10.0`) |
| `ThreeBody.Rendering` | SkiaSharp drawing shared by both apps: scene, camera, kosmilab intro (`IntroRenderer`) |
| `ThreeBody` | MAUI app (iOS, Android, Mac Catalyst, Windows) |
| `ThreeBody.TvOS` | Apple TV app (plain .NET for tvOS + SkiaSharp; not in the solution) |
| `ThreeBody.Tests` | xUnit: conservation laws, periodic-orbit returns, Pythagorean escape, chaos/regularity |

## About page and readings

Settings › About explains every reading and setting, lists the systems with their sources, and has a support
button that opens this repository's GitHub issues. The ⓘ button shows or hides all the readings at the top (remembered
between launches).

## Splash and intro

The launch image (`ThreeBody/Resources/Splash/splash.svg`, written by `python3 tools/make_splash.py`) shows the
figure-eight with its three stars and the *kosmilab* signature (`art/signature.svg`: the outlines from ShadowBox).
The animated intro (`IntroRenderer`, about 4 s, tap or press a remote button to skip) follows it on every platform.
The Apple TV icon layers and Top Shelf images are made by `dotnet run --project tools/ArtGen`.

## Apple TV

Siri Remote: swipe or press left/right to change system, up/down for speed, click to restart (a new random triple),
play/pause to pause. The screen saver is off while the app runs.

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
`SCENARIO=<id>` (figure8, lagrange, pythagorean, butterfly, moth, yinyang, dragonfly, goggles, hierarchical, random),
`SEED=<n>`, `SPEED=<x>`, `SKIP=<t>` (run ahead to time t), `SETTINGS=1`, `PAUSED=1`, `NO_INTRO=1`,
`CAPTURE=<seconds>` (save a page screenshot to the cache folder; the snapshot is blank on Mac Catalyst).
