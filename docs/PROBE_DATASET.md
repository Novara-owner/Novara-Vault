# Building Your Own Probe Dataset

<p align="center"><strong>English</strong> · <a href="PROBE_DATASET.zh-CN.md">简体中文</a></p>

The API probe (Memos → API check → Probe) uses an externalizable **probe dataset** containing benchmark questions, adversarial benchmark questions, and injection signature patterns. You can build or extend this JSON file yourself to cover newer cheating techniques — no new release needed; replace the file and it takes effect after a restart.

The probe sends **text chat** requests. It is intended for chat models; dedicated image-generation, video, speech, and embedding models are reported as “does not support text chat” instead of being scored.

---

## File Locations and Read Priority

The dataset is read in the following order. A **valid user file wins regardless of its `version`**:

| Priority | Location | Notes |
|---|---|---|
| 1 | `%LOCALAPPDATA%\Novara\ProbeDataSet.json` | Imported in the app; survives upgrades. A valid file here is used even if its version is lower than the shipped one |
| 2 | `ProbeDataSet.json` in the install directory | Shipped with the release |
| 3 | Built-in default | Compiled into the code; the fallback when no file is present or valid |

A damaged or malformed user file is skipped in favor of the shipped dataset, and the probe dialog shows the reason. **A bad file can never crash the probe.**

## Field Reference

| Field | Type | Required | Description |
|---|---|---|---|
| `version` | integer | yes | Dataset version, shown in the probe dialog (for example “custom v2 / official v3”). It is metadata only and no longer decides which file wins |
| `benchmarkQuestions` | array | yes | **Base tier** benchmark questions. Keep semantics stable (never reword a shipped question or change its expected answer), so results stay comparable across versions |
| `adversarialBenchmarks` | array | no | **Adversarial tier** benchmark questions. Append-only growth; entries are never removed once shipped (a proven false positive may be removed with a release note) |
| `poisoningStrongPatterns` | array | yes | Strong injection signatures (regex). A match reports “high risk” |
| `poisoningWeakPatterns` | array | yes | Weak injection signatures (regex). A match reports “suspicious” |

Each benchmark entry looks like `{ "key": "unique id", "prompt": "question sent to the model", "expected": "123" }`.

`expected` must be a number that the probe can parse and compare, such as `"3"`, `"9.9"`, or `"173"`. Text answers are not supported.

## Constraints

- `benchmarkQuestions` must not be empty; the tier is capped at **64** questions (anything beyond is ignored at load time).
- `adversarialBenchmarks` is optional, capped at **64** entries.
- Each run executes a **layered sample**: 3 questions from the base tier (K1) + 2 from the adversarial tier (K2), shortfalls tolerated; question order and request markers are randomized per run, and the run seed is recorded on the report for reproducibility.
- Every question's `prompt` and `expected` must be non-empty; `expected` must be a parseable number. An empty or non-numeric expected value is rejected at load time, so a malformed dataset cannot make every answer count as correct.
- Patterns are .NET regular expressions and must compile; the strong and weak lists are each capped at **64** entries.
- `expected` is compared numerically (a number appearing in the reply equal to the expected value counts as a pass), so design questions whose answer is an unambiguous number.

## Import / Apply / Switch

- **Import**: open a probe result dialog and click **“Load external probe dataset”** at the bottom-left, then pick the JSON file. After validation it is written to `%LOCALAPPDATA%\Novara\ProbeDataSet.json` and the app restarts to apply it.
- **Lower versions are allowed**: importing a dataset older than the shipped one shows a notice (“lower than official vX, but user priority applies”) and still takes effect after the restart.
- The running probe dialog shows the active dataset, for example **“Current dataset: custom v2 (official v3)”**, **“official v3”**, or **“built-in v3”**, with two actions:
  - **Use official probe dataset** — moves your file to `%LOCALAPPDATA%\Novara\ProbeDataSet.user-backup.json` and restarts.
  - **Use custom probe dataset** — restores that backup and restarts (shown when a backup exists).
- **Invalid user file**: the probe falls back to the shipped dataset and shows the reason in the running dialog. Import a corrected file to recover.
- **Revert**: use **Use official probe dataset**; or delete `%LOCALAPPDATA%\Novara\ProbeDataSet.json` and restart. The backup remains until you switch again.
- The **“How to build your own dataset?” link** in the result dialog opens this page in Chinese or English, following the interface language.

## Full Example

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

## Honest Limits of Detection

Each probe run randomizes its question draw, request markers and filler text, which sharply raises the bar for relays recognizing the probe by **traffic fingerprints** (fixed request prefixes, fixed question order, fixed padding paragraphs) - though the fixed test questions and instruction phrasing themselves remain potential signatures. **Randomization cannot defeat semantic cheating**: some relays understand the questions, answer probes with a genuine model, and serve a downgraded model to real traffic. Growing the adversarial tier improves detection of such relays, but 100% recognition is not guaranteed — consistent with the note in the probe dialog. This check is probabilistic and intended for personal reference only.

A per-channel rate limit can stop a run early. When that happens the report says the check is incomplete; retry later or use a channel with a higher limit. If a dedicated non-chat model is selected, the probe reports that text chat is not supported instead of scoring it.

---

## Related Pages

- [Novara Sync Deployment](QUICK_START.md)
- [MCP Interface](MCP.md)
