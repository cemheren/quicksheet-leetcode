# quicksheet-leetcode

> **LeetCode tracker for [QuickSheet](https://github.com/cemheren/QuickSheet)** — daily challenge, problem lookup, and user stats right on your desktop wallpaper or terminal spreadsheet.

## Features

- 📅 **Daily challenge** — today's problem with title, difficulty, acceptance rate, and link
- 🔍 **Problem lookup** — find any problem by number or slug
- 👤 **User stats** — Easy / Medium / Hard solve counts and global rank for any public profile
- ⚡ **60-minute cache** — problem list cached locally to avoid repeated API calls
- 🔒 **Zero NuGet dependencies** — uses `System.Net.Http` from .NET BCL only

## Install

```bash
git clone https://github.com/Deskworks/quicksheet-leetcode
cd quicksheet-leetcode
dotnet build -c Release
```

Register in QuickSheet by pointing to the built binary, or use the `quicksheet-extension.json` manifest.

## Usage

| Cell value | What it does |
|---|---|
| `lc: daily` | Today's LeetCode daily challenge |
| `lc: 1` | Problem #1 (Two Sum) |
| `lc: two-sum` | Problem by slug |
| `lc: stats alice` | Solve stats for user `alice` |
| `lc: help` | Show usage reference |

## Example output

```
📅 Daily — 2026-05-17
#1306   Jump Game III   🟡 Medium
Acceptance: 69.4%
https://leetcode.com/problems/jump-game-iii/
```

```
#1   Two Sum   🟢 Easy
Acceptance: 53.2%
https://leetcode.com/problems/two-sum/
```

```
👤 alice          Rank #42,000
Total solved: 350
🟢 Easy: 120   🟡 Medium: 190   🔴 Hard: 40
https://leetcode.com/alice/
```

## Protocol

Uses the standard [QuickSheet extension protocol](https://github.com/cemheren/QuickSheet#extensions):

- **Prefix:** `lc:`
- **Transport:** JSON-lines on stdin/stdout
- **Register:** `width=3, height=15`

Data source: [LeetCode public API](https://leetcode.com/api/problems/all/) and public GraphQL endpoint.

## Requirements

- .NET 9 SDK
- Internet access (LeetCode API)
- [QuickSheet](https://github.com/cemheren/QuickSheet)

---

Part of the [QuickSheet](https://github.com/cemheren/QuickSheet) extension ecosystem.
