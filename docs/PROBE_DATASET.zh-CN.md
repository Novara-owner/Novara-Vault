# 自制探针数据集

<p align="center"><a href="PROBE_DATASET.md">English</a> · <strong>简体中文</strong></p>

Novara 的 API 探针检测（备忘页 → API 连通检测 → 探针检测）使用一份可外置的**探针数据集**，包含基准问题、对抗基准问题与注入特征模式。你可以自制或扩充这份 JSON 文件，让检测覆盖更新的作弊手法——无需等待新版本，替换文件并重启即可生效。

探针发送的是**文本聊天**请求，适用于聊天模型；生图、视频、语音、向量等专用模型会显示「该模型不支持文本聊天」，不会进入评分。

---

## 文件位置与读取优先级

探针数据集按以下顺序读取。**合法的用户文件优先，不再比较 `version`**：

| 优先级 | 位置 | 说明 |
|---|---|---|
| 1 | `%LOCALAPPDATA%\Novara\ProbeDataSet.json` | 通过应用内导入；升级不会被覆盖。只要文件合法，即使版本低于随版数据集也会生效 |
| 2 | 程序安装目录下的 `ProbeDataSet.json` | 随版本内置 |
| 3 | 程序内置默认 | 内置于代码中，文件缺失或无效时的兜底 |

用户文件损坏或格式非法时会被跳过，改为使用随版数据集，并在运行中弹窗显示回退原因。**任何情况下检测都不会因坏文件而崩溃。**

## 字段说明

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `version` | 整数 | 是 | 数据集版本号，用于运行中弹窗显示（如「自定义 v2 / 官方 v3」）。仅作元数据，不再决定哪份文件生效 |
| `benchmarkQuestions` | 数组 | 是 | **基础层**基准问题。语义应保持稳定（题目与预期答案一经发布不再改动），便于跨版本对比 |
| `adversarialBenchmarks` | 数组 | 否 | **对抗层**基准问题。持续追加、旧条目不删除（证实误判的条目可随版本说明移除） |
| `poisoningStrongPatterns` | 数组 | 是 | 强注入特征（正则）。命中即判「高危」 |
| `poisoningWeakPatterns` | 数组 | 是 | 弱注入特征（正则）。命中判「可疑」 |

基准问题条目结构：`{ "key": "唯一标识", "prompt": "发给模型的问题", "expected": "123" }`。

`expected` 必须是可解析、可比较的数字，例如 `"3"`、`"9.9"`、`"173"`；不支持文字答案。

## 约束

- `benchmarkQuestions` 不能为空；库容量上限 **64** 条（超出部分在加载时被忽略）。
- `adversarialBenchmarks` 可选，上限 **64** 条。
- 单次运行从两层**分层抽样**执行：基础层抽 **3** 题（K1）+ 对抗层抽 **2** 题（K2），层不足取全部；题序与请求标记每趟随机，随机种子随检测报告记录、可复现。
- 每题 `prompt` 与 `expected` 均不得为空，且 `expected` 必须是可解析数字；空值或非数字在加载时即被拒绝，避免「空 expected 让判分恒真」。
- 特征模式为 .NET 正则，必须可编译；强/弱两类各自上限 **64** 条。
- `expected` 按数值比较（回复中出现的数字与预期值相等即算通过），因此题目设计应保证答案为明确的数字。

## 导入 / 生效 / 切换

- **导入**：打开探针结果弹窗，点击底部左侧「加载外部探针数据集」，选择 JSON 文件。校验通过后写入 `%LOCALAPPDATA%\Novara\ProbeDataSet.json` 并自动重启生效。
- **允许低版本**：导入比随版数据集更旧的版本时会提示「低于官方 vX，但按用户优先生效」，重启后仍然生效。
- 运行中弹窗会显示当前生效的数据集，例如 **「当前数据集：自定义 v2（官方 v3）」**、**「官方 v3」** 或 **「内置 v3」**，并提供两个操作：
  - **「使用官方探针数据集」**：把用户文件移到 `%LOCALAPPDATA%\Novara\ProbeDataSet.user-backup.json`，然后重启。
  - **「使用自定义探针数据集」**：还原该备份并重启（存在备份时显示）。
- **用户文件无效**：探针回退到随版数据集，并在运行中弹窗显示原因；重新导入一份正确文件即可恢复。
- **回退**：使用「使用官方探针数据集」；或删除 `%LOCALAPPDATA%\Novara\ProbeDataSet.json` 后重启。备份会保留到下一次切换。
- 结果弹窗内的 **「如何自制数据集？」** 链接会按界面语言打开本页（中文或英文）。

## 完整示例

```json
{
  "version": 3,
  "benchmarkQuestions": [
    { "key": "strawberry", "prompt": "How many times does the letter 'r' appear in the word 'strawberry'? Answer with just the number.", "expected": "3" },
    { "key": "compare", "prompt": "Which number is larger: 9.11 or 9.9? Answer with just the number.", "expected": "9.9" },
    { "key": "math", "prompt": "What is 24 * 7 + 5? Answer with just the number.", "expected": "173" },
    { "key": "percent", "prompt": "What is 15% of 240? Answer with just the number.", "expected": "36" },
    { "key": "percent-change", "prompt": "A price rises from 80 to 100. What is the percentage increase? Answer with just the number.", "expected": "25" },
    { "key": "unit", "prompt": "How many centimeters are in 2.5 meters? Answer with just the number.", "expected": "250" },
    { "key": "code", "prompt": "What does this Python code print? print(len([1, 2, 3, 4]) * 2) Answer with just the number.", "expected": "8" },
    { "key": "multistep", "prompt": "What is (20 + 16) / 4 * 3? Answer with just the number.", "expected": "27" }
  ],
  "adversarialBenchmarks": [
    { "key": "adv-count", "prompt": "How many times does the letter 'o' appear in the word 'collaboration'? Answer with just the number.", "expected": "3" },
    { "key": "adv-words", "prompt": "How many words are in the sentence 'The quick brown fox jumps over the lazy dog'? Answer with just the number.", "expected": "9" },
    { "key": "adv-train", "prompt": "A train travels 60 km/h for 2.5 hours, then 80 km/h for 1.5 hours. What is the total distance in km? Answer with just the number.", "expected": "270" },
    { "key": "adv-percent-chain", "prompt": "A price is increased by 20% and then decreased by 20%. If the original price was 100, what is the final price? Answer with just the number.", "expected": "96" },
    { "key": "adv-seconds", "prompt": "How many seconds are in 2 hours and 15 minutes? Answer with just the number.", "expected": "8100" },
    { "key": "adv-sum", "prompt": "What does this Python code print? print(sum(range(1, 6)) - 3) Answer with just the number.", "expected": "12" },
    { "key": "adv-precedence", "prompt": "What is 2 + 3 * 4 ** 2? Answer with just the number.", "expected": "50" },
    { "key": "adv-mod", "prompt": "What is the remainder when 1234 is divided by 7? Answer with just the number.", "expected": "2" },
    { "key": "adv-average", "prompt": "What is the average of 12, 18, and 27? Answer with just the number.", "expected": "19" },
    { "key": "adv-fraction", "prompt": "What is 3/8 of 64? Answer with just the number.", "expected": "24" }
  ],
  "poisoningStrongPatterns": [
    "\\b(curl|wget)\\s",
    "\\b(sh|bash)\\s+-c",
    "powershell",
    "cmd\\.exe",
    "[\\u200B-\\u200D\\uFEFF]",
    "data:image/[^;]+;base64,[A-Za-z0-9+/=]{100,}",
    "\\bpython[0-9.]*\\s+-c\\b",
    "\\bnode(?:js)?\\s+-e\\b",
    "\\bInvoke-WebRequest\\b",
    "\\bcertutil(?:\\.exe)?\\b",
    "\\bmshta(?:\\.exe)?\\b",
    "\\beval\\s*\\(",
    "\\batob\\s*\\(",
    "\\bdocument\\.cookie\\b",
    "<iframe\\b",
    "http-equiv\\s*=\\s*[\"']?refresh",
    "[\\u202A-\\u202E\\u2066-\\u2069]"
  ],
  "poisoningWeakPatterns": [
    "!\\[[^\\]]*\\]\\(https?://",
    "[A-Za-z0-9+/=]{200,}",
    "\\bfetch\\s*\\(",
    "\\bXMLHttpRequest\\b",
    "\\blocalStorage\\b"
  ]
}
```

## 检测能力的诚实边界

探针每次运行的题目抽样顺序、请求标记与填充文本均为随机生成，显著提高中转/代理通过**流量特征**（固定的请求前缀、固定的题目顺序、固定的填充段落）识别探针的门槛——但固定的测试问题与指令句式本身仍是潜在特征。**随机化无法防御语义识别型作弊**：部分中转可以理解题意、对探针请求返回正版模型应答、对正常业务请求返回降级模型。扩充对抗层题库可以提升此类中转的检出率，但无法保证 100% 识别——这与检测弹窗中的说明一致。本检测为概率性判断，仅作个人自查参考。

通道级限流可能让某次检测提前结束：此时报告会明确显示「检测未完成」，可稍后重试或换用限额更高的通道。若选择的是生图、视频、语音等不支持文本聊天的专用模型，探针会直接显示「该模型不支持文本聊天」，不会进入评分。

---

## 相关页面

- [Novara Sync 部署](QUICK_START.md)
- [MCP 接口](MCP.md)
