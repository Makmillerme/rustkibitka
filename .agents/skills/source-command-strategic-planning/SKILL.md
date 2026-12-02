---
name: "source-command-strategic-planning"
description: "Migrated source command `strategic-planning`"
---

# source-command-strategic-planning

Use this skill when the user asks to run the migrated source command `strategic-planning`.

## Command Template

# strategic-planning

Активує **strategic planning** для складних задач: ризик, залежності, покроковий план.

## Коли

- Складний рефактор або кілька плагінів
- Нова фіча з trade-off (платні моди, UI, деплой VPS)
- Нечіткий скоуп / ризик зламати прод на спільному VPS

## Як

1. Увімкни **Plan** mode (або залиш Plan, якщо вже в ньому).
2. Дотримуйся skill: [`.cursor/skills/strategic-planning/SKILL.md`](../skills/strategic-planning/SKILL.md).
3. Використовуй MCP **user-sequential-thinking** (`sequentialthinking`).
4. Після узгодження плану — закрий Plan, імплементуй в **Agent** з `/serena`.

Стек: [rust-server-stack.mdc](../rules/rust-server-stack.mdc). Не тягни Next.js / shadcn у цей репо.

Команда: **/strategic-planning**
