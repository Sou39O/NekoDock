# NekoDock 仓库协作说明

- 项目定位：Windows 独立桌面按键状态悬浮条（现代简约 · Gemini 猫萌系 · 0 延迟全局钩子）。
- 语义索引：`docs/Semantics.md`（UTF-8 无 BOM + LF）。
- 检索命令：`rg -nF '"<id>":' docs/Semantics.md` 与 `rg -nF 'S39O-<id>:' .`。
- 校验命令：`node "$HOME\.local\bin\semantics-check.mjs" .`。
- 补骨架命令：`python "$HOME\.local\bin\semantics-stub.py" . --write`。
- 扫描范围：由 `.semantics.json` 覆盖 `.cs`，跳过 `bin/`、`obj/`、`publish/`。
- ID 命名：全小写 `[a-z0-9-]+`，互不为前缀，不使用 `tool-` 前缀。
