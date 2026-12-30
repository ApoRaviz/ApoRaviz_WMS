# Project engineering rules

## Owner requirement: architecture is mandatory

The owner requires clear, maintainable Angular and ASP.NET Core 10 practices. The Angular application stays in `frontend/`. New API modules belong in the modular monolith in `backend-dotnet/`. Keep the NestJS implementation in `backend/` available for contract comparisons through 0.7. Preserve engineering quality throughout migration.

Read `docs/HANDOFF.md` before resuming work. The owner's current instructions determine whether implementation is active or paused.

## กฎร่วมของ ApoRaviz

ใช้ [กฎกลาง 24 ข้อ](../ApoRaviz_Workspace_Docs/WORKSPACE_RULES.md#phase-1) และ [ขั้นตรวจความรู้](../ApoRaviz_Workspace_Docs/AI_UPDATE_RULE.md#knowledge-check) ร่วมกับข้อจำกัดของโครงการ ประเมินความเสี่ยงตามงาน อธิบายภาพรวมเป็นภาษาไทยก่อน ไม่สอบหรือขอให้เล่ากลับ ถ้าเจ้าของให้คุยอย่างเดียว ขอแผน หรือห้ามแก้ไฟล์ ให้งดเขียนทุกที่และตอบในห้องเดิม งดสร้างห้องเรียนหรือ Page เพิ่ม

- ก่อนส่งมอบให้ AI ที่รับงาน [ตรวจงานเชิงรุก](../ApoRaviz_Workspace_Docs/WORKSPACE_RULES.md#proactive-review) ตามขอบเขตและความเสี่ยง ไล่จากการกระทำของผู้ใช้และสิทธิ์ที่ได้รับไปจนถึงผลที่บันทึก เทียบกฎธุรกิจ สัญญา API และผลต่อโมดูลเดิม ตรวจกรณีทำซ้ำหรือสำเร็จบางส่วนเมื่อเกี่ยวข้อง คงขั้นตรวจรับทางเทคนิคและรอเจ้าของสั่งเริ่มโมดูลถัดไป
- ก่อนจบทุกงานรวมถึงคำถามและการวิเคราะห์ ให้ AI ที่รับงานตรวจความรู้เอง หากไม่มีประเด็นใช้ซ้ำให้งดแก้ ถ้ามีให้ค้นและอ่านบทเดิม ครบแล้วส่งลิงก์ ขาดหรือผิดให้เติมหรือแก้ที่เดิม สร้างบทใหม่เฉพาะเมื่อจำเป็นและยังไม่มีที่เหมาะ
- ภายในขอบเขตที่อนุญาตให้บันทึกอัตโนมัติในเครื่องตาม [แนวทางเขียน](../ApoRaviz_Workspace_Docs/TEACHING_RULES.md) ใช้เฉพาะตัวอย่างที่ยืนยันได้และเปิดเผยได้ เก็บหลักฐานเฉพาะระบบในโครงการ ห้ามส่งข้อมูลลูกค้า ข้อมูลส่วนตัว ความลับ หรือบันทึกดิบไป WorkDocs
- เมื่อแก้ WorkDocs ให้ทำตาม [ขั้นตรวจ WorkDocs](../ApoRaviz_Workspace_Docs/docs/HANDOFF.md#ตรวจเมื่อแก้ไข) จากรากคลังนั้นและตรวจหน้าที่เปลี่ยน แล้วแจ้งผล ลิงก์ หรือเหตุผลที่ไม่แก้ในห้องงานเดิม หากไม่มีโฟลเดอร์ข้างเคียงให้เทียบ [ต้นฉบับบน GitHub](https://github.com/ApoRaviz/ApoRaviz_Workspace_Docs) ตามสิทธิ์ รุ่นอาจต่างกัน ถ้ายังตรวจหรือเขียนไม่ได้ให้แจ้งส่วนที่ค้าง ห้ามเผยแพร่ก่อนได้รับคำสั่ง

## การรับช่วงงาน

เริ่มจาก [คู่มือรับช่วง](docs/HANDOFF.md) และเอกสารต้นทางของงาน ตรวจสาขา HEAD และงานค้างก่อนใช้ข้อสรุปเดิม งานทั่วไปใช้ `main` ใน checkout เดิมเมื่อไม่มีงานอื่นปะปน หากต้องแยกการทดลองให้พิจารณาสาขาหรือ worktree ตามขอบเขตที่ตกลง

บันทึกวันที่ ฐานโค้ด หลักฐาน ผลกระทบ สิ่งที่ยังไม่ยืนยันและวิธีตรวจต่อในโครงการตามขอบเขตที่ได้รับ แยกข้อสันนิษฐานจากผลตรวจ คัดความรู้ตามกฎร่วมด้านบน ตรวจลิงก์ รวมถึงผล CI และการเผยแพร่ที่เกี่ยวข้องก่อนส่งงาน ห้ามบันทึกข้อมูลลับ ข้อมูลลูกค้า หรือ log ดิบ

## Owner learning and knowledge transfer for every module

Keep one development chat and one technical acceptance per module. Reuse the existing development chat named `ApoRaviz WMS · <id> — <module>` and keep cross-module decisions in the WMS overview. Preserve prior 0.1 and 0.2 learning chats as history. Do not create new learning chats.

Explain the work in plain Thai for a reader with no coding experience. Define technical terms on first use and follow one real user action through the system. Give a deeper walkthrough when the owner asks. Do not quiz the owner, request a teach-back, track learning progress or require confirmation of understanding. The owner will ask when something needs clarification.

- **Before implementation** explain the problem, expected behavior, scope, design choices, alternatives and trade-offs. Sketch the flow from the user to the affected components, APIs and data. Explain relevant system design principles through this example and describe what the owner can check.
- **During implementation** pause at meaningful milestones to show the actual files, functions and short code excerpts that implement each important rule. Explain what changed, why, how failures affect the user and how the design protects data and permissions. Call out changes to the agreed design as they arise.
- **In WMS** use `docs/learning/<module-id>-<slug>/README.md` for module-specific evidence when needed. Preserve existing guides. Link relevant WorkDocs topics where available and keep implementation details, decisions, local configuration, source links and QA evidence in this repository. Cover the applicable topics below across existing records and links. Do not create a lesson solely because a module exists. Distinguish observed results from proposed behavior and untested cases. Never include secrets, personal data or customer records.
  1. Overview and setup, including what was already present, installed, downloaded, configured or started. Identify services, Docker images, containers, volumes, ports and test versus live environments where relevant.
  2. A diagram of the implemented flow and a plain-language walkthrough of the relevant API, data model, table relationships and transaction boundaries.
  3. A guided tour of key files, functions and business rules, with reasons for the design.
  4. Safe owner checks with prerequisites, steps, expected results and what each result proves.
  5. Troubleshooting by symptom, safe first checks, recovery and when to stop.
  6. Realistic customer and senior developer questions with ready-to-read answers for reference.
- **Before the next module** record the development chat, knowledge decision with relevant links or reason for no change, technical acceptance and next step in `docs/HANDOFF.md`. Preserve prior acceptance when adding documentation retrospectively. Include verified results, remaining risks and the authorized scope in the handoff to the overview and next development chats when requested. Wait for owner testing and acceptance of the current module and explicit authorization to start the next. Reading or discussing the lesson is optional.

## Backend

- In .NET keep feature registration, typed HTTP endpoints, use cases and Npgsql/Dapper persistence separate. Use ASP.NET Core policies and resource checks for scoped actions when those modules migrate. Reuse the same connection and transaction for related writes and audits.
- Use the stable .NET 10 SDK selected by `backend-dotnet/global.json`. Never run the legacy initializer against an unverified database. Keep one writer per data set and owner acceptance between modules.
- Apply the NestJS-specific conventions below to the existing reference backend during transition.

- Organize by feature/domain (Auth, Users, Roles, Projects), with explicit module imports and exports.
- Controllers handle routing, HTTP input/output and cookies, delegating use cases to focused services. No SQL or business workflows in controllers.
- Services own business rules and transaction boundaries. Do not pass Express Request/Response into business services or attach route decorators to them.
- Repositories own parameterized queries and persistence mapping. Operations in a transaction must share its database client; preserve locking and authorization revalidation.
- Define typed DTOs and validate untrusted input at the API boundary. Keep persistence entities, public response models and request DTOs distinct where their contracts differ. Never expose password hashes or session tokens in public models.
- Use guards for authentication/authorization entry checks. Enforce project scope and relevant business permissions on the server; retain transactional checks when state can change concurrently.
- Keep bootstrap/configuration in main/app wiring. No catch-all AccessService, controller, utility file or service that contains unrelated features.
- For centrally allocated generated entity identities, use bigint identity internal keys and bigint foreign keys. Keep stable public IDs and human-facing business codes separate. Preserve API identities when migrating existing data; never coerce database bigint values into JavaScript Number. Natural role/permission keys and security token hashes are intentional exceptions. Document any different choice with workload evidence.
- Schema changes must include populated-data migration/rollback tests, validated constraints, access-path indexes and deployment/restore notes. Performance claims require measurements with stated workloads and limits, not assumptions from a data type alone.

## Frontend

- Organize by feature. Keep shared code limited to reusable UI and cross-feature infrastructure.
- Within growing features, group related screens and form sections into meaningful subfolders. Co-locate each component's TypeScript/template/styles and its tests; keep editor-only draft logic beside the editor. Feature-wide API/models may remain at the feature root. Avoid flat directories containing many unrelated screens and avoid creating folders solely for file types or single shared model files.
- Components own presentation, user interaction and local form/UI state. Delegate HTTP and reusable business workflows to focused services.
- Separate API access, session/shared state and feature responsibilities as needed; do not replace one large component with one large service.
- Define models and API request/response types in dedicated files near their owning feature. Avoid duplicate definitions and imports of domain types from service implementations.
- Guards own route access checks, not server authorization. Shared UI must not depend on feature-specific business logic.
- Keep substantial templates/styles in their appropriate files. Small inline templates are acceptable when they remain easy to understand.

## Dependency and code quality

- Keep responsibilities explicit and dependencies one-way. Avoid circular imports, cross-layer shortcuts, unbounded files and unrelated logic grouped by convenience.
- Use strict typing. Prefer unknown plus validation over any. Handle loading, success, failure, cancellation and retry where applicable.
- Prefer the simplest structure that respects these boundaries. Do not add generic base repositories, factories, interfaces, global stores or extra libraries without a concrete need.
- Follow the project's chosen stack. Verify version-dependent framework guidance against installed versions and official documentation before adopting it.
- Refactoring preserves API contracts, data, security invariants and accepted UX unless the owner requests a behavior change. Protect secrets and user-owned changes.

## Required completion checks

- Follow [QA selection](docs/HANDOFF.md#เลือกชุดตรวจตามงาน) for the checked-out version. Cover the applicable baseline, each changed module and affected existing flows. Keep the selection and evidence links in the handoff as modules evolve. Report checks run, results, omissions and reasons.
- Review architecture as well as behavior: file responsibilities, dependency direction, DTO/model placement, SQL ownership, component/service separation and maintainability.
- Run checks appropriate to the changed layers: type/build checks, meaningful unit/integration tests and browser flows. Add regression coverage for reproduced bugs; never weaken tests just to pass a refactor.
- Check authorization, transaction/locking behavior, session revocation and error handling when those paths change.
- Tests passing alone does not establish architectural quality. Resolve material structural violations within the changed scope before calling work complete; report remaining limitations honestly.
- Deliver changes with their purpose, verification evidence, the knowledge decision and any applicable links, plus relevant migration/operational notes. Observe the technical acceptance and start authorization requirements above.
