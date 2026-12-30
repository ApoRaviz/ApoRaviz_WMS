# ApoRaviz WMS

ระบบจัดการคลังสินค้าหลายลูกค้าและหลาย Project พัฒนาใน Git repository เดียว เปิดโฟลเดอร์นี้ใน VS Code เพื่อทำงานกับ Angular และ C#

**เริ่มที่ [สถานะปัจจุบันและข้อความส่งต่อ](docs/HANDOFF.md)** ดูเงื่อนไขเริ่มงานและผลตรวจรับล่าสุดก่อนใช้คำสั่งใด ๆ ใช้หนึ่งแชทพัฒนาและหนึ่งรอบตรวจรับทางเทคนิคต่อโมดูล คุยเรื่องข้ามโมดูลในแชทภาพรวม ก่อนปิดงานให้ [ตรวจความรู้](AGENTS.md#กฎร่วมของ-aporaviz) และส่งลิงก์บทที่เกี่ยวข้องในห้องเดิม งดเปิดห้องเรียนใหม่

## โครงสร้างระหว่างย้าย Backend

| ส่วน | หน้าที่ | พอร์ตในเครื่อง |
| --- | --- | --- |
| [frontend/](frontend/README.md) | Angular 22 + Tailwind CSS 4 เรียก API เดิมผ่าน proxy | 4200 |
| [backend/](backend/) | NestJS ระบบอ้างอิงสำหรับ Login, Users, Roles, Project และ Project Setup | 3000 |
| [backend-dotnet/](backend-dotnet/) | ASP.NET Core 10 แยกจากระบบเดิม มี Health, Login และเปลี่ยนรหัสผ่าน | 5081 |
| [ฐานทดสอบ .NET](backend-dotnet/compose.yaml) | PostgreSQL 18 ใน Compose `apo-wms-foundation` | 55433 |

เก็บ NestJS จนผ่านการเปรียบเทียบและตรวจรับ 0.7 ให้มีผู้เขียนข้อมูลเพียงระบบเดียวต่อชุดข้อมูล คง Angular ต่อ NestJS เพราะ .NET ยังไม่มี `me`, Logout และ API งานอื่น

## อ่านตามงาน

- **ตรวจ 0.2** · [ลอง Login และเปลี่ยนรหัสด้วยบัญชีจำลอง](docs/qa/0.2-authentication-password.md) · [ตามโค้ดและอ่านบทเรียน](docs/learning/0.2-authentication-password/README.md)
- **เรียนรู้ 0.1** · [เริ่มบทเรียนจาก Docker ถึง C# และวิธีดูเมื่อระบบมีปัญหา](docs/learning/0.1-foundation/README.md) · [เทียบสอง Volume ในภาพและไฟล์ที่สร้างบนเครื่อง](docs/0.1-docker-guide.md)
- **พัฒนาหรือตรวจรับ** · [กฎวิศวกรรม](AGENTS.md) · [สถาปัตยกรรม](docs/ARCHITECTURE.md) · [เลือกชุดตรวจตามงาน](docs/HANDOFF.md#เลือกชุดตรวจตามงาน) · [สัญญา API เดิม 24 จุด](docs/qa/0.1-api-contracts.md)
- **เทียบระบบเดิม** · [ทดสอบ Angular และ Playwright](frontend/README.md) · [บัญชีและสิทธิ์ NestJS](docs/MODULE1-TEST.md) · [พฤติกรรม Project Setup](docs/qa/2026-10-03-project-setup.md)
- **ดูแลฐานเดิม** · [สำรอง กู้คืน และตรวจ migration 003](docs/qa/2026-10-03-internal-bigint-ids.md) การเริ่ม NestJS รัน migration อัตโนมัติ ตรวจฐานปลายทางก่อนเสมอ ฐานที่พอร์ต 5433 แยกจากชุดทดสอบ 0.1

ใช้ `backend-dotnet.cmd` สำหรับ .NET และ `backend.cmd` สำหรับ NestJS คำสั่ง Windows ของ Node ใช้ Node 24.21.0 ใน `.tools/` หรือเลือก Node ของระบบแล้วใช้คำสั่งในโฟลเดอร์ที่เกี่ยวข้อง เก็บ `.env`, `.local/` และ `.tools/` นอก Git

## เอกสารย้อนหลัง

“Module 1” ในเอกสารกันยายน–ตุลาคม 2026 หมายถึงระบบบัญชีและสิทธิ์เดิม เลขโมดูลระหว่างย้าย Backend เริ่มที่ 0.1 และแยกจากระยะ 1 ของ Project และ Subproject ให้ยึดแผนที่ลิงก์ใน [HANDOFF](docs/HANDOFF.md) สำหรับงานที่จะทำต่อ

- [โจทย์ MVP เดิม](docs/Prompt%20%E2%80%94%20WMS%20MVP%20for%20Small%20Warehouse.md) · [ต้นแบบ Login](docs/PROTOTYPE-REVIEW.md) · [ต้นแบบ Inbound](docs/prototypes/inbound/README.md)
- [แบบเดิม](docs/superpowers/specs/) · [แผนงานเดิม](docs/superpowers/plans/) · [บันทึกส่งต่องานเดิม](docs/archive/HANDOFF-2026-09-10.md)

`exp/` เป็นแหล่งอ้างอิงนอก repository นี้ เครื่องมือ UI เช่น [UI UX Pro Max](https://github.com/nextlevelbuilder/ui-ux-pro-max-skill) อยู่ใน `.agents/` เฉพาะเครื่อง การเพิ่มสกิลต้องได้รับคำสั่งจากเจ้าของก่อน
