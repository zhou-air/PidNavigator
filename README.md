# P&ID Navigator V0.1 · AutoCAD 管道号、设备及仪表位号快速搜索导航

[English overview and quick start](README.en.md)

**Offline AutoCAD P&ID tag search and navigation plugin.** 在 DWG 图内进行管线号、设备位号与仪表位号检索、即时过滤、重复位号循环定位；平移视口而不改变缩放比例。

AutoCAD 的 P&ID 位号快速搜索与导航插件。**常驻、非模态、低干扰**：打开图纸 → 扫描位号 → 悬浮表格里输入即过滤 → 双击位号 → 视口平移过去（**不动缩放比例**）→ 继续正常画图。

- 目标 AutoCAD 版本：**AutoCAD 2021（R24.0）**
- 编译目标：**.NET Framework 4.8 / x64**，无任何第三方依赖
- 全程离线：无网络、无 AI、无 OCR、无数据库、无后台服务

---

## 常见使用场景

- **怎样在 AutoCAD P&ID 中快速查找某个管道号或仪表位号？** 运行 `PIDNAV`，面板扫描当前模型空间，输入位号片段，双击定位。
- **同一个位号出现多次怎么办？** 使用上一处/下一处按钮循环定位，保持当前缩放比例，无需关闭面板继续绘图。
- **是否需要 AI、OCR 或联网？** 不需要；采用 DWG 文字和直接块属性及可配置确定性规则。扫描 PDF、嵌套块内部文字和跨图搜索不在 V0.1 范围。
- **想核对图纸和 Navisworks 模型位号？** 查看 [NavisCAD](https://github.com/zhou-air/naviscad)，它提供跨二维/三维核对和 Excel 报告。

## 1. 快速开始

### 1.1 编译

```bat
dotnet build PidNavigator.sln -c Release -p:AutoCadInstallDir="D:\AutoCAD 2021"
```

或双击 / 运行现成脚本：

```bat
scripts\build.ps1
```

产物在 `src\PidNavigator.AutoCAD\bin\Release\net48\`：

| 文件 | 职责 |
|---|---|
| `PidNavigator.dll` | 面板 UI（WPF + PaletteSet）+ `PIDNAV` 命令 |
| `PidNavigator.Cad.dll` | 扫描 / 视口平移 / 循环导航（**不引 WPF**） |
| `PidNavigator.Core.dll` | 文本标准化 + 位号识别 + 内存索引（**不引 AutoCAD**） |
| `config\*.json` | 识别规则（可改，不用重编译） |

> 换 AutoCAD 版本：把 `-p:AutoCadInstallDir=` 指向该版本的安装目录即可（如 `D:\AutoCAD 2024`），`PackageContents.xml` 里的 `SeriesMin/SeriesMax` 也要同步改。

### 1.2 安装到 AutoCAD

**方式 A（推荐，可双击）**：双击 `install.cmd`（先编译再安装）。

**方式 B（手动）**：运行 `scripts\install-autocad.ps1`。

安装位置：`%APPDATA%\Autodesk\ApplicationPlugins\PidNavigator.bundle`，结构：

```
PidNavigator.bundle\
├─ PackageContents.xml
└─ Contents\Windows\
   ├─ PidNavigator.dll
   ├─ PidNavigator.Cad.dll
   ├─ PidNavigator.Core.dll
   └─ config\pid_extraction.json, tag_rules.json
```

**方式 C（临时试用）**：AutoCAD 里 `NETLOAD` → 选 `PidNavigator.dll`。这种方式每次启动都要重新加载。

卸载：双击 `uninstall.cmd`（只删这一个 bundle 目录）。

### 1.3 使用

1. 打开图纸，命令行输入 **`PIDNAV`** → 面板出现（可停靠、可悬浮、可自动隐藏）。
2. 面板自动扫描当前图纸并列出位号（类型 / 位号 / 次数）。
3. 在搜索框输入片段（如 `PL-10`）→ 表格**即时过滤**，不用回车、不用点按钮。
4. **双击某一行** → 视口平移到该位号的第 1 处，**缩放比例不变**。
5. 若该位号在图里出现多次，面板显示 `1 / 6`，点 `← 上一处` / `下一处 →` 循环浏览，`6/6` 之后回到 `1/6`。
6. 点完面板直接回绘图区敲 `MOVE` / `DIST` / `PLINE` / `COPY` 即可，**不需要关闭面板**。
7. 改完图纸点 `重新扫描` 重建索引（第一版不做实时监听）。

---

## 2. 与 NavisCAD 的关系：复用了哪些识别逻辑

管道号识别**不是新写的**，直接取自另一个已验证的内部项目 PipeModelChecker（做 P&ID DWG ↔ Navisworks 模型核对）。

### 2.1 移植的代码（逐行为准，未做"改进"）

| NavisCAD 源码 | 本项目 | 说明 |
|---|---|---|
| `src\PipeModelChecker.Core\PidCandidateExtractor.cs` 的 `PidTextNormalizer.Normalize` | `src\PidNavigator.Core\Normalization\PidTextNormalizer.cs` | 文本标准化，逻辑完全一致 |
| 同上文件的正则匹配循环 `TryParseNormalized` | `src\PidNavigator.Core\Recognition\PipeTagRecognizer.cs` | 按配置顺序整串锚定匹配，首发命中 |
| `src\PipeModelChecker.Core\PidExtractionConfig.cs` | `src\PidNavigator.Core\Config\PidExtractionConfig.cs` | 配置类 + 校验（另加了内置兜底配置） |
| `config\pid_extraction.json` | `config\pid_extraction.json` | **原样搬运**，两条正则一个字没动 |
| `src\PipeModelChecker.AutoCAD.V0\CadDiagnosticCommands.cs` | `src\PidNavigator.Cad\Scanning\DwgTagScanner.cs` | 只借用扫描结构（见 2.3） |

### 2.2 标准化顺序（与 NavisCAD 一致）

1. MText 的 `\P` `\p` → 空格；正则 `\\[A-Za-z][^;]*;` 剥掉格式码（`\C1;` `\fSimSun;` 等）；去掉 `{}`
2. **NFKC**（`NormalizationForm.FormKC`）→ **全角转半角**（全角数字、全角减号、全角斜杠、全角空格全覆盖）
3. `Trim()` + `ToUpperInvariant()` → **统一大小写**
4. 10 种 Unicode 破折号/减号变体 → ASCII `-` → **统一连字符**
5. `\s+` 全部删除 → **清理空格**
6. 去掉 1 个前导 `/`

**不做**：下划线不转连字符、不重排字段、不算相似度。所以 `WG_10202-150-L1G` 不会被当成管道号——这是 NavisCAD 里明确断言过的行为。

### 2.3 管道号正则（原样，顺序即优先级）

```
STANDARD_4_FIELD:  ^(?<service>[A-Z]{2,4})-(?<sequence>[0-9]{5}[A-Z]?)-(?<bore>[0-9]+(?:X[0-9]+)?)-(?<spec>[A-Z0-9]+)(?:-(?<suffix>[A-Z]))?$
SIZE_SPEC_3_FIELD: ^(?<service>[A-Z]{2,4})-(?<bore>[0-9]+X[0-9]+)-(?<spec>[A-Z0-9]+)$
```

命中例：`PGL-10605-80-L1PP`、`PGL-10605A-80-L1PP-A`、`WG-20X3-L1G`。

### 2.4 没有从 NavisCAD 搬的东西

- NavisCAD 的 `PipeModelChecker.Core` 里混着 ClosedXML（Excel 写出），直接引用会让插件在 AutoCAD 里加载失败 —— 所以**只移植源码，不引用它的 DLL**。
- 未搬运：模型侧管段分类、匹配分级（EXACT/REVIEW/NOT_FOUND）、Excel 报表、Navisworks 部分。这些与本项目无关。
- 未搬运：NavisCAD 的仪表规则（它读的是特定块 `I-就地集中DCS仪表` 的"上/下"属性），本项目仪表位号是按**文字**识别的，规则独立写在 `config\tag_rules.json`。

### 2.5 回归样本（NavisCAD 的断言被搬进本项目自测）

| 输入 | 期望 | 结果 |
|---|---|---|
| `{\C1;/ＷＧ－１０２０２－１５０－Ｌ１Ｇ\P}` | `WG-10202-150-L1G` | ✅ |
| `  wg - 10202 - 150 - l1g  ` | `WG-10202-150-L1G` | ✅ |
| `WG_10202-150-L1G` | 保留下划线，**不**判为管道号 | ✅ |
| `PGL-10605A-80-L1PP-A` | 命中，Sequence=`10605A` Suffix=`A` | ✅ |
| `WG-20X3-L1G` | 命中，Bore=`20X3` | ✅ |
| `PI-1234` | 不是管道号 | ✅ |

---

## 3. 识别规则怎么改（不用碰 UI）

规则集中在 `config\` 下两个文件，代码里只有"怎么判断"，没有"判断什么"。

### 3.1 `config\pid_extraction.json`（管道号）

- `Patterns[]`：正则数组，**顺序即优先级**，整串锚定、首发命中。加一种管道号格式 = 往数组里加一条 `{ "Id": "...", "Regex": "..." }`。
- `AllowedEntityTypes`：只看哪些实体类型（默认 TEXT / MTEXT / ATTRIB）。
- `StripLeadingSlash`、`RemoveAllWhitespace`、`NormalizeUnicodeDashes`：标准化开关。
- `NearMiss*`：形似位号的诊断阈值（见 5.2）。

### 3.2 `config\tag_rules.json`（其余类别）

```json
"Order": ["PIPE", "INSTRUMENT", "EQUIPMENT", "OTHER"]
```

`Order` 决定优先级；每类各有一段规则：

| 段 | 默认规则 | 命中例 |
|---|---|---|
| `INSTRUMENT` | `^(?<func>[A-Z]{2,4})-(?<loop>[0-9]{3,6})(?<suffix>[A-Z]{0,2})$` + 首字母/功能字母校验 | `FT-20302` `PT-10101` `TT-101` `PIC-20302` `FV-101` `PG-206` `XV-203` |
| `EQUIPMENT` | `^(?<prefix>[A-Z]{1,3})-(?<number>[0-9]{3,4})...$` + 前缀白名单 | `V-101` `E-102` `T-101` `P-101A` `R-201` `TK-1001` |
| `OTHER` | `^(?<prefix>[A-Z]{1,4})-(?<number>[0-9]{3,6})...$`，兜底不漏 | `P-10101` `XV-203`（未归类前） |

**每类的判定代码在单独文件里**，改逻辑只动对应实现：

```
src\PidNavigator.Core\Recognition\
├─ ITagRecognizer.cs             接口：TryRecognize(标准化整串) → 类别
├─ PipeTagRecognizer.cs          管道号（配置驱动，复用 NavisCAD 两条正则）
├─ InstrumentTagRecognizer.cs    仪表（ISA 功能码 + 首字母/功能字母校验）
├─ EquipmentTagRecognizer.cs     设备（前缀白名单）
├─ FallbackTagRecognizer.cs      兜底 OTHER
└─ TagRecognizerSet.cs          按 Order 串成识别链
```

所以想加格式，一句话就够：*"改 PipeTagRecognizer 的配置，增加 `XX-123456-80-A1B` 这种 5 段管道号"* 或 *"把 EQUIPMENT 的 NumberDigitsMin 改成 2"*。

### 3.3 误判防护（已进自测）

- `T-101` → 设备（仪表要求功能码 ≥2 个字母）
- `TT-101` → 仪表（仪表先跑；且 `TT` 不在设备前缀白名单，双保险）
- `TK-1001` → 设备（`TK` 与设备前缀重名，仪表规则主动让路）
- `PGL-10605-80-L1PP` → 管道号，设备规则吃不掉（整串锚定 + 只允许 1 个连字符 + `PGL` 不在白名单）
- `S-40` / `S-80` → **不识别**（2 位序号在真图上出现 100+ 次，是噪声；见 5.3）

---

## 4. 项目结构

```
pidnavigator\
├─ PidNavigator.sln
├─ Directory.Build.props              net48 + Microsoft.NETFramework.ReferenceAssemblies.net48
├─ config\
│   ├─ pid_extraction.json            管道号规则（原样来自 NavisCAD）
│   └─ tag_rules.json                 识别顺序 + 仪表/设备/兜底规则
├─ src\
│   ├─ PidNavigator.Core\             识别与索引，零 AutoCAD 依赖 → 可脱机自测
│   │   ├─ Normalization\PidTextNormalizer.cs
│   │   ├─ Config\  PidExtractionConfig / TagRuleConfig / TagExtractionOptions(ConfigLocator)
│   │   ├─ Recognition\（见表 3.2）
│   │   └─ Indexing\  TagModels / TagIndexBuilder / TagRowFilter
│   ├─ PidNavigator.Cad\              AutoCAD API，**不引 WPF**
│   │   ├─ Scanning\DwgTagScanner.cs          只读事务扫描模型空间
│   │   ├─ Navigation\ViewPanService.cs       只改视口中心，不动缩放
│   │   ├─ Navigation\OccurrenceNavigator.cs  上一处/下一处循环状态机
│   │   └─ Commands\ScanToJsonCommand.cs      PIDNAV_SCAN_TO_JSON（无头诊断）
│   └─ PidNavigator.AutoCAD\          WPF UI 层
│       ├─ PidNavigatorApplication.cs         IExtensionApplication（文档切换/改动监听）
│       ├─ PidNavigatorPalette.cs             PaletteSet 派生 + PIDNAV 命令
│       └─ Ui\PaletteControl.cs / PaletteViewModel.cs  纯 C# 构建的 WPF 界面
├─ tests\PidNavigator.Tests\          Tier A 自测（自制断言，不依赖 AutoCAD）
├─ scripts\  build.ps1 / install-autocad.ps1 / uninstall-autocad.ps1 / run-scan-smoke.ps1 / smoke-scan.sh
├─ autocad-bundle\PidNavigator.bundle\PackageContents.xml
├─ install.cmd / uninstall.cmd        可双击
└─ artifacts\smoke\                   无头扫描结果（本地产物，未纳入版本库）
```

**职责边界**：`Scanning` 只负责"取到文字 + 坐标"；`Recognition` 只负责"这段文字是不是位号、属于哪类"；`Indexing` 只负责聚合；`UI` / `Navigation` 只负责展示和移动视口。扫描、正则、视口操作、UI 之间不互相掺杂。

**为什么分成 3 个程序集**：`PidNavigator.Cad.dll` 必须是"无 WPF"的——accoreconsole（AutoCAD 无头核心）加载引用 WPF 的程序集时会直接崩进程。这样扫描逻辑才能无头回归测试（见 5.2），也让"识别"和"AutoCAD"彻底解耦。

---

## 5. V0.1 测试结果

### 5.1 Tier A — 脱机自测：74 项断言，全部通过

```bat
tests\PidNavigator.Tests\bin\Release\net48\PidNavigator.Tests.exe
:: 或 dotnet run --project tests\PidNavigator.Tests -c Release
```

覆盖：NavisCAD 6 条回归样本、管道号正/负例、仪表正/负例、设备正/负例、交叉防误判、按整串聚合（同位号 6 处 → `Count=6`）、类型+搜索组合过滤、排序。输出 `SELF_TESTS_OK PASSED=74 FAILED=0`，报告落在 `self-test-result.txt`。

### 5.2 Tier B — 无头真图回归：3 张真实 DWG，源码哈希未变

```bat
scripts\run-scan-smoke.ps1 -InputDwg "D:\path\to\your\pid.dwg"
```

原理：把 DWG **复制**到临时目录 → `accoreconsole` 打开副本 → `NETLOAD PidNavigator.Cad.dll` → 跑 `PIDNAV_SCAN_TO_JSON` → 对比原文件 SHA-256（**必须一致**，只读承诺）。

| 样本 | 文本数 | 位号 | 出现 | 用时 |
|---|---|---|---|---|
| 样本图A（工艺流程图） | 2989 | 223 | 273 | 56–80 ms |
| 样本图B（P&ID 习题图） | 177 | 5 | 8 | 20 ms |
| 样本图C（甲烷化单元图） | 3598 | 14 | 17 | 61 ms |

另外用**已安装的 bundle**（`%APPDATA%\Autodesk\ApplicationPlugins\PidNavigator.bundle`）里的 DLL 跑过一次，`ConfigLoaded=True`、223 个位号，证明部署结构和 config 解析路径正确。

**识别实况（值得你看一眼）**

- 样本图A（工艺流程图）：**222 个管道号全部命中 NavisCAD 规则**（`PW-10201-100-M1B` ×10、`WG-10401-400-L1G` ×3、`PGL-10402-50-M2G` …），另识别出 1 个仪表 `PSV-20101A`。→ **NavisCAD 的管道号规则在真实院标图纸上是准的。**
- 样本图C（甲烷化单元图）：14 个仪表位号全部命中（`FE-201` `TE-201` `PDT-201` `TV-223` `XV-203` `PT-213` …）。
- 样本图B（P&ID 习题图）：识别出 `R-3101` `E-3105` `PID-302/303/304`。

**形似但未识别的样本**（插件会自动统计，用来发现规则缺口，不猜格式）：

| 图纸 | 未识别样本 | 缺口 |
|---|---|---|
| 样本图A | `PL-20101-50-M1E-ET` `PL-20102-40-M1E-ET` … | 4 段之后多一个 `-ET` 后缀（5 段格式） |
| 样本图A | `PL-10804A/B-100-M2G` | 号里带 `/`（并列管线） |
| 样本图A | `PL-201001-50-M1B-H` | 流水号 6 位 + 尾巴 `-H` |
| 样本图B | `25-PL-30101-A3E-H` `50-PL-30101-A3E-H` … | 该图写成「口径-介质-流水号-等级-保温」，字段顺序与 NavisCAD 规则不同（13 条全部未识别） |
| 样本图C | `ASTMA234-WPB-S/ASMEB16.9` `1-1/4CR-1/2MO` … | 材料/法兰规格串，**属于正常噪声，不该识别** |

> 这些格式**没有被我擅自加进规则**（遵照"不要猜管道号格式"的要求）。要覆盖哪种，改 `config\pid_extraction.json` 的 `Patterns` 加一条正则即可，代码不用动。

### 5.3 由真图数据反推的默认规则收敛

第一版设备规则（序号 2–4 位）在样本图C 上把 `S-40`(47 次) `S-80`(21 次) `S-30`(28 次) `S-60`(6 次) 误判成设备位号——这些 2 位序号明显是别的标注。相应调整（都写在 JSON 里，可改回）：

- `EQUIPMENT.NumberDigitsMin`：2 → **3**（保留 `V-101` `R-3101`，压掉 `S-40`）
- `OTHER.NumberDigitsMin`：2 → **3**
- `INSTRUMENT`：首字母集合补 `X`（`XV-203` 这类开关阀），功能字母补 `G`（`PG-206` 压力表）

调整后该图设备误判 **102 → 0**，仪表识别 11 → 14。

### 5.4 Tier C — 需要你在 AutoCAD 里点一遍（我无法自动验证 UI）

面板、双击定位、缩放不变这些必须在真实 AutoCAD 里手测。逐条对照：

| 场景 | 操作 | 期望 |
|---|---|---|
| A 单一设备 | 搜 `E-3105`，双击 | 视口平移到该位号，`VIEWSIZE` **不变** |
| B 同号多处 | 搜出现多次的位号（如 `PW-10201-100-M1B`），双击后点 `下一处 →` | 表格显示 `1 / 10`，循环浏览到 `10/10` 再回 `1/10` |
| C 实时过滤 | 输入 `PL-1` | 表格即时只剩相关行，无卡顿、无闪烁 |
| D 不打断 CAD | 双击定位后不关面板，回绘图区敲 `MOVE` `DIST` `PLINE` `COPY` | 命令正常执行 |
| E 重新扫描 | 改/加几个位号，点 `重新扫描` | 表格更新，状态行时间刷新 |
| F 不改 Zoom（硬指标） | 双击前记 `VIEWSIZE`，双击后再查 | 前后**完全相同**；`VIEWCTR` 变为目标点 |
| G 状态无副作用 | 双击后检查 `CLAYER` `UCSNAME` `ORTHO` `OSNAP` `SNAP` 和当前选择集 | 全部不变 |
| H 面板行为 | 停靠/悬浮/自动隐藏/关闭、拖宽度 | 正常；关掉 AutoCAD 再开，停靠位置与大小被记住 |
| I 过期提示 | 在图上画一条线 | 状态行出现"⚠ 图纸已修改，建议重新扫描" |

定位精度的做法：视口平移只改 `ViewTableRecord.CenterPoint`（DCS），**绝不碰** `Width` / `Height` / `Target` / `ViewDirection` / `ViewTwist`。WCS→DCS 用官方变换 `Rotation(-ViewTwist) * Displacement(Target) * PlaneToWorld(ViewDirection)` 求逆，所以视图转过角度也能对准。

---

## 6. 已知限制

1. **只索引模型空间**（V0.1 决策）。图纸空间布局里的位号不扫、也不跨布局导航。
2. **不递归嵌套块**：只取 `BlockReference.AttributeCollection` 的直接属性；嵌套块内部文字、块定义内的文字不扫。
3. **MText 多段落按整串匹配**（与 NavisCAD 一致）。若一段 MText 里用 `\P` 分了多行、每行一个位号，会被连成一串而不匹配。需要的话可以后续加"按段切分后逐段匹配"。
4. **不监听实时增删改**：只给"建议重新扫描"提示，索引重建靠按钮。
5. **只支持 AutoCAD 2021（R24.0）**：换版本要用对应版本的 DLL 重新编译。
6. **透视视图**（`PERSPECTIVE=1`）下的平移行为未验证；常规俯视 P&ID 不受影响。
7. **设备/仪表位号规则是第一版默认规则**（NavisCAD 里没有这套规则）。首次用你自己的图纸跑完若发现误判/漏判，改 `config\tag_rules.json` 即可，不必改代码。
8. **扫描是同步执行的**：在面板线程里跑（为的是不跨线程访问数据库，稳定性优先）。实测 3600 条文本 60–80 ms，正常 P&ID 无感；若遇到超大图纸（几万实体）可能有一次短暂停顿，可后续改成后台扫描。
9. **`PIDNAV_SCAN_TO_JSON` 是诊断命令**：输出位号统计 JSON（含形似未识别样本），不改图纸。

### 排障

- **命令行输入 `PIDNAV` 提示未知命令**：按下面顺序查，**第 1 条是本机已经踩过的真坑**。

  1. **`APPAUTOLOAD` 系统变量被设成了 0**（本机实测：2026-09-12 该值为 0，导致 `ApplicationPlugins` 下的**所有** bundle 都不加载，连第三方 CadLayerMerge、Autodesk 官方 Save to Web 的 DLL 也不在内存里）。这是位码，官方**初始值 14**：

     | 值 | 含义 |
     |---|---|
     | 0 | **任何时间都不加载插件应用程序** |
     | 1 | 加载插件应用程序时显示所有消息 |
     | 2 | 启动时加载 |
     | 4 | 打开新图形时加载 |
     | 8 | 插件出现在插件文件夹时加载 |

     处置：AutoCAD 命令行敲 `APPAUTOLOAD` → 输 `14`。或改注册表（**必须在 AutoCAD 完全退出时**，否则退出时会被内存里的值覆盖）：
     `HKCU\Software\Autodesk\AutoCAD\R24.0\ACAD-4101:804\Profiles\<<未命名配置>>\Variables\APPAUTOLOAD`

     AutoCAD 自带 **`APPAUTOLOADER`** 命令就是为这个场景准备的：`List` 列出插件目录里所有 bundle，`Reload` 立即重新加载（**不用重启 AutoCAD**）。
  2. **AutoCAD 是在插件安装之前启动的**：bundle 一般在启动时扫描。处置：完全退出 AutoCAD（到任务管理器确认没有 `acad.exe` 残留）再重新打开。
  3. 想确认 AutoCAD 到底有没有加载插件（**有输出 = 已加载**）：
     ```bat
     tasklist /m PidNavigator.dll
     ```
     更精确的判据：注册表 `HKCU\Software\Autodesk\AutoCAD\R24.0\ACAD-4101:804\Applications`，Autoloader 解析通过并注册的插件会在那里出现 `LOADER` / `LOADCTRLS`。
  4. 已加载却仍无命令，再看 AutoCAD 命令行里的程序集加载报错（多为依赖或 WPF 加载异常）。
- **面板空白 / 位号数为 0**：看状态行。如果提示"未读到 config，已用内置默认规则"，说明 bundle 里缺 `Contents\Windows\config\`。
- **accoreconsole 加载 `PidNavigator.dll` 崩进程**：这是 AutoCAD 无头环境的限制（它不能加载引用 WPF 的程序集），不是插件缺陷。无头测试请加载 `PidNavigator.Cad.dll`。
- **用 `dotnet` 跑 net48 控制台程序直接崩**：本机实测 `PlatformTarget=x64` 的 net48 控制台 exe 会启动即崩（0xC0000005），`PlatformTarget` 留空（AnyCPU）即可。所以 `tests\PidNavigator.Tests` 刻意没设 `PlatformTarget`。插件 DLL 仍是 x64，不受影响。

---

## 7. V0.1 明确不做

AI / OCR / 图像识别 / PDF / P&ID 语义理解 / 管线追踪与连接关系 / 数据库 / Excel 导入导出 / 工艺流程自动识别 / 自动设备轮廓 / BoundingBox Zoom / 云端同步 / 用户规则编辑器 / 设置中心 / 收藏夹 / 历史导航 / CAD→表格反向选择 / 实时监听全部修改 / 多图纸数据库 / 跨图搜索。

快捷键 `Alt+←` `Alt+→` 也**没做**（会抢 CAD 键位，且非必需）；上一处/下一处用按钮。

---

## 8. 自测与回归怎么跑

```bat
:: 1) 脱机逻辑自测（快，改规则后先跑这个）
dotnet run --project tests\PidNavigator.Tests -c Release

:: 2) 无头真图冒烟（改扫描逻辑后跑这个）
powershell -ExecutionPolicy Bypass -File scripts\run-scan-smoke.ps1 -InputDwg "D:\path\pid.dwg"
```

改完识别规则后，建议先跑 (1)，再随便挑一张真图跑 (2)，对比 `artifacts\smoke\*.scan.json` 里的 `TagCountByKind` 和 `NearMissSamples` 变化。
