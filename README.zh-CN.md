# CS Demo Map

[English](README.md) | 简体中文

CS Demo Map 是一个面向 Counter-Strike 2 的比赛回放与胜率分析项目。导入 `.dem` 录像后，可以在交互式雷达地图上查看比赛进程，并结合玩家状态、装备和炸弹情况，观察当前回合的胜率变化。

网页回放支持 **Dust II 和 Mirage** 的回合胜率。导入录像后，程序按 Demo 内记录的地图自动选择模型。

![浅色分析工作台 — 设计概念预览](docs/assets/light-analysis-concept.png)

*浅色分析工作台设计概念图。图中数据仅作示意，并非真实模型输出；实际界面细节可能有所不同。*

## 主要功能

- **Demo 导入与地图回放**：读取 CS2 比赛录像，在雷达地图上展示玩家位置、朝向、血量、武器和装备。
- **人物平滑显示**：在相邻回放采样之间插值人物位置和朝向；死亡、跨回合和异常跳位时直接切换，原始采样与预测数值保持不变。
- **整回合复盘**：查看完整胜率曲线与事件组前后对比，点击曲线定位或回看事件发生前的过程。
- **交互式播放控制**：支持播放、暂停、时间跳转和倍速，便于定位并反复查看关键时刻。
- **轨迹与道具展示**：显示玩家移动路线、投掷物、烟雾和燃烧区域，支持按需切换显示图层。
- **回合胜率预测**会在回放中显示双方当前回合的获胜概率、地图和模型版本。
- **内置示例模式**：无需准备真实 Demo 或模型，即可通过模拟数据体验回放界面。

回放采用俯视雷达视角，重点呈现站位与局势变化，不提供游戏内的第一人称画面。

## 胜率预测说明

模型使用录像当前时刻已知的信息进行预测，除约每秒的常规采样外，还在击杀、下包、开始拆包和取消拆包时补充预测。胜率数值不做插值。预测目标是**当前回合的胜方**，不涉及整张地图或整场比赛的最终结果。

胜率用于辅助理解局势，不是确定的胜负结论。回合开局、双方人数相同或信息不足时，预测仍存在较大不确定性。

整回合复盘曲线包含后续事件，供事后分析使用。事件对比展示前后胜率及百分点变化，不能据此断言因果。旧导入需要重新导入，才能生成新增的复盘数据。

胜率卡片同时显示预测对应的录像时间。回合准备阶段、结束后或当前预测不可用时，会清空旧值，避免造成误读。

模型缺失或加载失败时，Demo 导入和回放仍可使用，界面会提示胜率预测不可用。

## 快速体验

项目目前以源码形式提供，需要在本地安装依赖并启动。

体验示例只需 **Node.js 20.19+（20.x）或 22.12+**。下载或克隆项目后，在项目根目录打开终端（Windows 可使用 PowerShell），执行：

```bash
npm install
npm run dev:web
```

上述命令会安装前端依赖并启动示例界面，首次安装需要联网。

启动后访问 [http://localhost:5173](http://localhost:5173)，实际地址以终端输出为准。使用期间请保持服务运行。

示例模式使用内置模拟数据。导入真实 Demo 需要启动完整服务，步骤如下。

## 本地运行与 Demo 导入

完整回放服务还需要 **.NET SDK 10.0 或更新版本**。启用胜率预测还需要 **Python 3 和 pip**。

在项目根目录安装依赖：

```bash
npm install
dotnet restore apps/api/CsDemoMap.Api.csproj --artifacts-path .artifacts/dotnet
```

需要胜率预测时，安装 Python 依赖：

```bash
python -m pip install -r requirements-inference.txt
```

仓库提供两套[最小推理包](models/replay/)，安装依赖后即可使用。训练数据和真实录像由使用者自行保管。

如果示例服务仍在运行，先按 `Ctrl+C` 停止，再启动完整服务：

```bash
npm run dev
```

启动后访问 [http://localhost:5173](http://localhost:5173)：

1. 在页面右上角选择 CS2 的 `.dem` 或单场 `.dem.gz` 文件。
2. 等待导入完成，页面会显示读取和处理进度；大文件耗时可能较长。
3. 使用播放控件、时间条和倍速选项进行复盘。
4. 模型可用时，回合进行过程中会显示双方胜率；否则仅提供回放。

使用结束后，可在终端按 `Ctrl+C` 停止服务。

## 独立残局预测与 GSI 录制（实验）

完整独立模块已迁至 [`codex/endgame-model` 分支](https://github.com/wyn0n0/CSMapWinPredict/tree/codex/endgame-model)，包含预测与 GSI 源码、已训练权重、示例和安装说明。下载整个分支后按[快速开始](https://github.com/wyn0n0/CSMapWinPredict/tree/codex/endgame-model/endgame_prediction#下载并预测)运行，无需重新训练。`main` 当前目录已移除该模块；原回放界面、API 和生产默认模型保持不变。

模型仍为开发候选，已完成首场 GSI／同场 Demo 比对及 CT 拆弹器字段省略修复，跨比赛准确性仍需验证，见 [GSI 使用说明](https://github.com/wyn0n0/CSMapWinPredict/blob/codex/endgame-model/endgame_prediction/gsi/README.md)。

## 开发状态

截至 **2026-10-23**：

- **已实现**：浅色回放工作台、人物平滑显示、整回合胜率复盘、事件前后对比、道具展示，以及配套模型的回合胜率预测。
- Mirage 保留原有权重。Dust II 首版使用 28 场训练和 7 场开发验证，仍需用新比赛评估效果。
- **实验阶段**：独立残局预测、GSI 接收与录制已实现；站位特征的模型对照已完成开发评估，正式采用仍需新比赛验证。自动局势解说仍在研发，上述实验均未接入用户界面。

## 当前限制

- 主界面分析已录制的 Demo；GSI 数据通过独立实验脚本接收，尚未接入主界面。
- 网页胜率仅用于 Mirage 和 Dust II。其他地图或模型不可用时仍可回看录像与事件。
- 大型 Demo 的处理时间和内存占用可能较高。
- 导入记录暂不持久保存，重启服务后需要重新导入。

<details>
<summary>配置与开发：模型设置、验证命令和相关文档</summary>

### 模型配置

程序按以下配置为两张地图独立加载模型。

| 地图 | 默认目录 | 特征版本 |
| --- | --- | --- |
| Mirage | `models/replay/de_mirage` | `mirage-semantics-v4.2` |
| Dust II | `models/replay/de_dust2` | `dust2-semantics-v4.2` |

仅加载可信来源的模型。程序会核对地图、版本、文件校验值和自检结果。一张地图启动失败时，另一张地图仍可预测。

如需调整 Python 命令或模型目录，可在 Windows PowerShell 中配置后启动：

```powershell
$env:WinInference__PythonExecutable = "python"
$env:WinInference__ModelDirectory = "models/replay/de_mirage"
$env:WinInference__Dust2ModelDirectory = "models/replay/de_dust2"
npm run dev
```

启动后可分别查看 [Mirage 状态](http://localhost:5088/api/win-model/status) 和 [Dust II 状态](http://localhost:5088/api/win-model/status?mapName=de_dust2)。`ready` 表示可用。修复模型或升级服务后，请重启 API 并重新导入录像。

### 开发验证

修改代码后，可按需要执行类型检查、测试与构建，或查看工具命令：

```bash
npm run typecheck
npm test
npm run build
npm run test:groups -- --help
npm run cli -- --help
```

运行测试前需安装对应依赖，部分检查还需要本地模型或 Demo。模型训练和批量数据处理应使用新的输出目录，避免覆盖已有结果。

更多资料：

- [项目架构](docs/architecture.md)
- [数据处理命令](apps/cli/DeveloperCommandHelp.cs)
- [胜率评估工具](tools/win_experiment.py)
- [站位数据检查工具](tools/audit_win_spatial.py)

</details>

## 致谢

录像读取使用 [demofile-net](https://github.com/saul/demofile-net)（MIT 许可证）。Simple Radar 地图素材来自 [cs-hud](https://github.com/drweissbrot/cs-hud)。素材来源与使用说明见[第三方声明](THIRD_PARTY_NOTICES.md)。
