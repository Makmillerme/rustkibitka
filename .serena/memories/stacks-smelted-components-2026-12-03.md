# Stacks 1.1.2 (2026-12-03)

**Файл:** `plugins/rates/Stacks.cs`

| Item | Stack |
|------|------|
| wood/stones/*ore/metal.refined/sulfur/charcoal | **5000** |
| metal.fragments (МФ/МВК) | **1000** |
| cloth | **2000** |
| lowgradefuel | **1000** |
| crude.oil | **500** |
| diesel_barrel | **100** |
| Component (не vehicle.*) | **50** |

ForceStack мігрує старий JSON на LoadConfig.
VPS log: `mf=1000 ore/refined=5000/5000 lgf/crude/diesel=1000/500/100`.

Пояснення «чому метал 1000»: лише **metal.fragments**; руда й плавлений лишаються 5000.