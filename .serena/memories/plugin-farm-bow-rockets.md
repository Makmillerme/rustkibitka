# BowRockets

## 1.1.2 + AdmTool 1.8.4
- Session ON → `AdmToolSet(true)` but `_disabled` so rockets OFF by default.
- Panel «Ракети з лука» → `SetSessionBow(true/false)`.
- Bug was SetActive always `AdmToolSet(false)`, so SetSessionBow no-op’d.
