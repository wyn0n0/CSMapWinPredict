# CS Demo Map

English | [简体中文](README.zh-CN.md)

CS Demo Map is a Counter-Strike 2 replay and win-probability analysis project. It turns `.dem` recordings into an interactive radar replay, showing match progress alongside round-win estimates based on player status, equipment and the bomb situation.

Replay supports round-win probabilities for **Dust II and Mirage**. The map recorded inside each Demo selects the model automatically.

![Light analysis workbench — design concept preview](docs/assets/light-analysis-concept.png)

*Design concept preview for the light analysis workbench. Values are illustrative, not real model output; the implemented interface may differ in details.*

## Features

- **Demo import and map replay:** Read CS2 recordings and display player positions, facing direction, health, weapons and equipment on a radar map.
- **Smooth player motion:** Interpolate player positions and facing between replay samples, with guards for deaths, round changes and discontinuous movement. Source samples and prediction values stay unchanged.
- **Round review:** Inspect a whole-round win-probability chart and grouped event comparisons; select a point or replay the lead-up to an event.
- **Interactive playback:** Play, pause, seek and adjust playback speed to locate and review key moments.
- **Movement and utility layers:** View player trails, projectiles, smoke and fire areas, with individual display layers that can be toggled as needed.
- **Round-win prediction** shows both teams’ probabilities, the map and the model version during replay.
- **Built-in example:** Explore the replay interface with simulated data, without a real Demo or model.

The replay uses a top-down radar view to highlight positioning and changes in the round. It does not reproduce the game’s first-person view.

## About win predictions

The model uses information available at the current point in the recording, with regular estimates about once per second and additional estimates at kills, bomb plants and defuse starts/cancellations. Probability values are not interpolated. The prediction target is **the current round winner**, not the final result of the map or match.

Win probability provides context for reviewing a round, rather than a definite outcome. Predictions remain uncertain early in a round, with equal player counts, or when information is limited.

The whole-round review chart includes later events and is intended for retrospective analysis. Event comparisons show before/after estimates and percentage-point changes; these changes do not establish causation. Existing imports must be reimported to generate the new review data.

The probability card includes the recording time associated with its estimate. It clears during round preparation, after the round ends, or when a current prediction is unavailable, to avoid displaying outdated results.

If the model is missing or fails to load, Demo import and replay remain available. The interface indicates that predictions are unavailable.

## Quick start

The project is currently distributed as source code and runs locally after installing its dependencies.

The example requires only **Node.js 20.19+ (20.x) or 22.12+**. Download or clone the project, open a terminal in the project root (PowerShell on Windows), and run:

```bash
npm install
npm run dev:web
```

These commands install the frontend dependencies and start the example interface. The initial installation requires internet access.

Open [http://localhost:5173](http://localhost:5173), or the address shown in the terminal. Keep the service running while using the app.

Example mode uses built-in simulated data. To import a real Demo, start the full service as described below.

## Local setup and Demo import

The full replay service requires **.NET SDK 10.0 or later**. Install **Python 3 and pip** to enable win predictions.

Install dependencies from the project root:

```bash
npm install
dotnet restore apps/api/CsDemoMap.Api.csproj --artifacts-path .artifacts/dotnet
```

For win predictions, install the Python dependencies:

```bash
python -m pip install -r requirements-inference.txt
```

The repository includes two [minimal inference bundles](models/replay/). You can use them after installing the dependencies. Training data and real Demos stay local.

If the example service is still running, stop it with `Ctrl+C`, then start the full service:

```bash
npm run dev
```

Open [http://localhost:5173](http://localhost:5173), then:

1. Select a CS2 `.dem` file or a single-match `.dem.gz` archive in the upper-right corner of the page.
2. Wait for the import to complete. The page shows reading and processing progress; larger files may take longer.
3. Review the match using the playback controls, timeline and speed settings.
4. When the model is available, round-win estimates appear during play. Otherwise, replay remains available without predictions.

Stop the service with `Ctrl+C` in the terminal when finished.

## Standalone endgame prediction and GSI recording (experimental)

The complete standalone module has moved to the [`codex/endgame-model` branch](https://github.com/wyn0n0/CSMapWinPredict/tree/codex/endgame-model). It includes prediction and GSI source code, trained weights, examples and installation instructions. Download the entire branch and follow its [quick start](https://github.com/wyn0n0/CSMapWinPredict/tree/codex/endgame-model/endgame_prediction#下载并预测); no retraining is required. The module is absent from the current `main` tree, and the replay interface, API and production model remain unchanged.

The model remains a development candidate. One same-match GSI/Demo comparison and a CT defuse-kit missing-field fix have been completed; cross-match accuracy still requires validation. See the [GSI guide](https://github.com/wyn0n0/CSMapWinPredict/blob/codex/endgame-model/endgame_prediction/gsi/README.md).

## Development status

As of **2026-10-23**:

- **Implemented:** A light replay workbench, smooth player motion, whole-round probability review, event comparisons, utility displays and round-win prediction with a compatible model.
- Mirage keeps its original weights. The first Dust II model uses 28 training matches and 7 development matches. Its performance on new matches remains to be evaluated.
- **Experimental:** Standalone endgame prediction, GSI reception and recording are implemented. Spatial-feature model comparisons have completed development evaluation; adoption still requires new-match validation. Automatic situation commentary remains in development. These experiments are not integrated into the interface.

## Limitations

- The main interface analyzes recorded Demos. GSI input is handled by separate experimental scripts and is not integrated into the interface.
- Predictions cover Mirage and Dust II. Other maps and unavailable models retain replay and event review.
- Large Demos may require substantial processing time and memory.
- Import records are not yet saved between sessions. Demos must be reimported after restarting the service.

<details>
<summary>Configuration and development: model settings, validation and documentation</summary>

### Model configuration

The API loads each map independently using these defaults.

| Map | Default directory | Feature version |
| --- | --- | --- |
| Mirage | `models/replay/de_mirage` | `mirage-semantics-v4.2` |
| Dust II | `models/replay/de_dust2` | `dust2-semantics-v4.2` |

Only load trusted models. The service verifies map identity, versions, file hashes and test predictions. If one model fails, the other map can still provide predictions.

To override the Python command or model directory, configure these values in Windows PowerShell before starting:

```powershell
$env:WinInference__PythonExecutable = "python"
$env:WinInference__ModelDirectory = "models/replay/de_mirage"
$env:WinInference__Dust2ModelDirectory = "models/replay/de_dust2"
npm run dev
```

Check [Mirage status](http://localhost:5088/api/win-model/status) or [Dust II status](http://localhost:5088/api/win-model/status?mapName=de_dust2). A healthy model reports `ready`. Restart the API and reimport the Demo after upgrading or repairing a bundle.

### Development checks

After changing code, run the relevant type checks, tests and build, or view the available tool commands:

```bash
npm run typecheck
npm test
npm run build
npm run test:groups -- --help
npm run cli -- --help
```

Install the relevant dependencies before running checks. Some checks also require a local model or Demo. Use a new output directory for model training and batch data processing to avoid overwriting previous results.

Further reading:

- [Project architecture](docs/architecture.md)
- [Data processing commands](apps/cli/DeveloperCommandHelp.cs)
- [Prediction evaluation tool](tools/win_experiment.py)
- [Player-position data checker](tools/audit_win_spatial.py)

</details>

## Credits

Match recording support uses [demofile-net](https://github.com/saul/demofile-net), licensed under MIT. Simple Radar map artwork comes from [cs-hud](https://github.com/drweissbrot/cs-hud). See [third-party notices](THIRD_PARTY_NOTICES.md) for sources and usage details.
