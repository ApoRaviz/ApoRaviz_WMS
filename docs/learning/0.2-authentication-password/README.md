# เรียนรู้ 0.2 · เข้าระบบครั้งแรกและเปลี่ยนรหัสผ่าน

ลองดูบรรทัดที่ได้จาก [เครื่องมือตรวจรับ](../../qa/0.2-authentication-password.md) บนฐานจำลองเมื่อ 29 ธันวาคม 2026

```text
OK  201 password changed, 401 for old cookie and temporary password
OK  Node verified .NET scrypt, 201 new login, mustChangePassword=false
```

**เปลี่ยนรหัสครั้งเดียวเกิดอะไรขึ้นบ้าง** เลข 201 บอกว่าเครื่องนี้ได้รับรอบการเข้าใช้ใหม่ เมื่อเอาบัตรเก่าหรือรหัสชั่วคราวกลับไปลอง ระบบตอบ 401 จากนั้นโปรแกรมเดิมตรวจรหัสใหม่ที่ C# สร้างได้ และผู้ใช้ไม่ต้องเปลี่ยนรหัสซ้ำ สองบรรทัดนี้มาจากบัญชีที่สร้างและลบในรอบทดสอบ อ่านได้ตามสะดวก การตรวจรับทางเทคนิคยังรอเจ้าของ

## บทเรียนใน WorkDocs

เริ่มที่ [เปลี่ยนรหัสผ่านแล้วทำไมยังเห็นข้อผิดพลาด](../../../../ApoRaviz_Workspace_Docs/aspnet-core/authentication-and-passwords.md) มีตัวอย่างห้องสมุดและลำดับการยืนยันข้อมูล เปิดคำอธิบายเพิ่มเติมเรื่อง [ยืนยันตัวตน](../../../../ApoRaviz_Workspace_Docs/backend/concepts/authentication.md) · [ค่าตรวจรหัสผ่าน](../../../../ApoRaviz_Workspace_Docs/backend/concepts/password-hashing.md) · [Cookie และ Session](../../../../ApoRaviz_Workspace_Docs/backend/concepts/session-cookie.md) · [จำกัดความถี่](../../../../ApoRaviz_Workspace_Docs/backend/concepts/rate-limiting.md) ลิงก์ใช้เมื่อวางสองโครงการไว้ข้างกัน

## ตามการกดปุ่มใน WMS

ในชุดตรวจ Edge ผู้ใช้ชื่อจำลองมีสิทธิ์ดู Project Apo กรอกรหัสชั่วคราวแล้วถูกพาไป `/password` แม้พยายามเปิด `/projects` ตรง ๆ เมื่อเปลี่ยนรหัสสำเร็จจึงเห็นปุ่มเข้าโปรเจกต์ Apo

```mermaid
flowchart TD
    A["Angular กดเข้าสู่ระบบ"] --> B["POST /api/auth/login"]
    B --> C["จองโควตา IP และชื่อผู้ใช้"]
    C -->|"เกิน 5 ครั้ง"| R["429 รอก่อนลองใหม่"]
    C --> D["Identity Core ตรวจรหัส scrypt เดิม"]
    D --> E["ล็อกบัญชี ตรวจซ้ำ สร้าง Session และยืนยัน"]
    E --> F["เตรียม cookie แล้วอ่าน Project"]
    F -->|"รหัสชั่วคราว"| G["Angular เปิด /password"]
    G --> H["POST /api/auth/password"]
    H --> I["ตรวจรหัสปัจจุบันและรหัสใหม่"]
    subgraph T["ธุรกรรมเปลี่ยนรหัสใน PostgreSQL"]
        J["ล็อก users แล้วล็อก sessions และตรวจซ้ำ"]
        J --> K["บันทึกรหัสใหม่และถอนทุก Session เดิม"]
        K --> L["สร้าง Session ใหม่และยืนยันทั้งชุด"]
    end
    I --> J
    J -->|"ถูกรีเซ็ตหรือหมดอายุ"| X["401 ยกเลิกการเปลี่ยน"]
    L --> M["เตรียม cookie ใหม่แล้วอ่าน Project"]
    M -->|"อ่านได้"| N["201 แสดง Project ตามสิทธิ์"]
    M -->|"ฐานอ่านรายการไม่ได้"| O["503 แต่ส่ง cookie ที่ยืนยันแล้ว"]
```

**ในตารางจริง** บัญชีหนึ่งแถวใน `users` มีหลายรอบการเข้าใช้ใน `sessions` ผ่าน `user_id` เมื่อเปลี่ยนรหัสจะลบรอบเก่าทุกเครื่องและเพิ่มรอบใหม่ ค่าใน cookie เป็นเลขสุ่มที่แปลงเป็นข้อความ ฐานเก็บเฉพาะค่าตรวจ ไม่ส่งรหัสหรือบัตรใน JSON ที่ Angular อ่าน สำหรับสมาชิก รายการ Project มาจาก `memberships` ที่เชื่อมผู้ใช้กับ `projects` และบทบาทใน `roles` ส่วน `role_permissions` บอกสิทธิ์ของบทบาท การเห็น Project ร่างของผู้จัดการยังไม่ได้ให้สิทธิ์เข้าทำงานในคลัง

## เปิดโค้ดทีละจุด

| ไฟล์และตำแหน่ง | ลองอ่านว่าเกิดอะไรขึ้น |
| --- | --- |
| [AuthApiService](../../../frontend/src/app/core/auth/auth-api.service.ts) และ [ตัวตรวจหน้า](../../../frontend/src/app/core/auth/guards.ts) | โค้ด Angular เดิมส่งชื่อกับรหัสและตรวจ `mustChangePassword` ถ้าเป็นจริงให้ไปหน้าเปลี่ยนรหัส |
| [AuthModule](../../../backend-dotnet/src/Wms.Api/Auth/AuthModule.cs) และ [SessionAuthentication](../../../backend-dotnet/src/Wms.Api/Auth/SessionAuthentication.cs) | ฝั่ง API ตรวจบัญชีและอายุบัตร นโยบายปกติปฏิเสธงานที่ต้องปลดรหัสชั่วคราวด้วย 403 เปิดให้ผู้ที่มี Session เปลี่ยนรหัสของตนเองได้ |
| [Login](../../../backend-dotnet/src/Wms.Api/Auth/Login.cs) และ [LoginThrottle](../../../backend-dotnet/src/Wms.Api/Auth/LoginThrottle.cs) | `TryReserve` นับก่อนรอผล รวมคำขอพร้อมกัน ล้างเมื่อเข้าสำเร็จหรือครบ 15 นาทีหลังครั้งล่าสุดที่รับไว้ |
| [ตัวเชื่อมบัญชี](../../../backend-dotnet/src/Wms.Api/Auth/Persistence/IdentityUserStore.cs) และ [LegacyPasswordHasher](../../../backend-dotnet/src/Wms.Api/Auth/Passwords/LegacyPasswordHasher.cs) | Identity Core อ่านบัญชีเดิม เก็บรูปแบบที่ [NestJS](../../../backend/src/security.ts) ตรวจได้ เมื่อถูกต้องคืน `Success` จึงไม่มีการเปลี่ยนรหัสตอน Login |
| [ChangePassword](../../../backend-dotnet/src/Wms.Api/Auth/ChangePassword.cs) และ [AuthRepository](../../../backend-dotnet/src/Wms.Api/Auth/Persistence/AuthRepository.cs) | ดูลำดับ `LockUserAsync`, `LockSessionAsync`, `ChangePasswordAsync`, `IssueAsync` และ `CommitAsync` ทุกการเขียนใช้ธุรกรรมเดียวกัน ถ้าสร้างบัตรใหม่ล้มเหลว รหัสและบัตรเก่ายังใช้ได้ |
| [AuthEndpoints](../../../backend-dotnet/src/Wms.Api/Auth/AuthEndpoints.cs) และ [SessionProjects](../../../backend-dotnet/src/Wms.Api/Auth/Persistence/SessionProjects.cs) | หลังยืนยันข้อมูล `OnStarting` เตรียมแนบ cookie ตอนส่งคำตอบ แล้วจึงขอรายการ Project หากอ่านไม่ได้ยังส่งบัตรที่ยืนยันแล้วได้เมื่อการเชื่อมต่อยังอยู่ |

## อะไรเพิ่มในเครื่อง

- **เขียนในโครงการ** เพิ่ม C# ใน `Auth/` ชุดทดสอบและตัวตรวจสองตัว ดู [ผลทดสอบและคำสั่ง](../../qa/0.2-authentication-password.md) โค้ดสร้างตารางสำหรับฝึกอยู่ในตัวตรวจเท่านั้น ตัว API เองไม่ย้ายฐานอัตโนมัติ
- **ดาวน์โหลด** เพิ่ม [BouncyCastle.Cryptography 2.7.0](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) ผ่าน NuGet สำหรับ scrypt และบันทึกรุ่นใน lockfile ส่วน Identity Core ใช้ของ ASP.NET Core ที่มีอยู่
- **ใช้ของเดิม** Angular, NestJS, Node, Edge, Playwright, Npgsql และ Dapper รวมถึงฐานทดสอบ PostgreSQL 18 และ volume `apo-wms-foundation_foundation_data` จาก 0.1 ดู [ผัง Docker](../0.1-foundation/README.md) สร้าง image API จาก Dockerfile ใหม่และแทนเฉพาะ container API เปิดไว้ที่ 5081 ฐานที่ 55433 ยังคงเป็น container เดิม
- **ใช้เฉพาะชุดฝึก** คำสั่งตรวจรับใช้ `auth_preview` คงตารางและข้อมูล Project ตัวอย่างไว้ แต่ลบบัญชีสุ่มกับ Session ของรอบนั้น ส่วน Edge และ xUnit ใช้พื้นที่ชื่อสุ่มแยกและลบหลังจบ ไม่ใช้ข้อมูลจริง พอร์ต 4200 ยังชี้ 3000 และไม่ได้เปิด NestJS กับฐานเดิม 5433

## ลองตรวจและหาสาเหตุ

เริ่มจาก [วิธีตรวจด้วยคำสั่งเดียว](../../qa/0.2-authentication-password.md) ถ้าต้องการดูผลอย่างเดียวให้อ่านตารางในหน้านั้น ไม่ต้องเปิดฐานหรือกรอกข้อมูลส่วนตัว

| อาการ | ตรวจอย่างปลอดภัย |
| --- | --- |
| พอร์ต 5081 ไม่ตอบ | เปิด [live](http://127.0.0.1:5081/api/health/live) และ [ready](http://127.0.0.1:5081/api/health/ready) ตรวจชื่อชุดทดสอบใน Docker ถ้าชื่อฐานหรือ volume ต่างออกไปให้หยุด |
| Health ผ่านแต่ตัวตรวจบอกว่า API ไม่พร้อม | รุ่น 0.1 มีแค่ Health ตรวจว่า container API ใช้รุ่น 0.2 และไม่ได้เปิด API อีกตัวทับพอร์ต |
| 400 หรือ 429 | ตรวจว่ารหัสยาว 12–128 ตัว แตกต่างจากเดิม และรหัสปัจจุบันถูกต้อง หากเกินโควตาให้รอ หลีกเลี่ยงกดซ้ำ |
| 503 หลังเปลี่ยนรหัส | การบันทึกอาจสำเร็จแล้ว รอระบบกลับมาและลองเปิดหน้าเดิมก่อนส่งคำขอซ้ำ อย่าสรุปจากเลข 503 เพียงอย่างเดียว |
| ตัวตรวจหยุดที่ marker หรือ cleanup | หยุดและบอกชื่อขั้นที่ล้มเหลว เก็บ volume ไว้ ห้ามลบตาราง รีเซ็ต Docker หรือส่งไฟล์รหัสผ่าน |

**ลูกค้าถามว่าพนักงานทุกคนต้องตั้งรหัสใหม่ไหม** บัญชีที่ใช้รูปแบบเดิมเข้าต่อได้ ผู้ที่ใช้รหัสชั่วคราวยังต้องเปลี่ยนตามเดิม ผลครั้งนี้ยืนยันกับข้อมูลจำลองเท่านั้น

**ทีมพัฒนาถามว่าทำไมต้องล็อกซ้ำหลังตรวจรหัส** ระหว่างที่ C# คำนวณ ผู้ดูแลอาจรีเซ็ตรหัสไปแล้ว การอ่านซ้ำขณะล็อกป้องกันคำขอเก่าสร้าง Session หรือเขียนทับ ดู [การจำลองคำขอที่ชนกัน](../../../backend-dotnet/tests/Wms.Api.Tests/Auth/AuthTransactionTests.cs)

**ทีมพัฒนาถามว่าถอยกลับได้แค่ไหน** พิสูจน์แล้วว่า NestJS อ่านรหัสที่เปลี่ยนและ Session จาก .NET ในฐานจำลองได้ การสลับระบบทั้งชุดยังต้องซ้อมใน 0.7 โดยห้ามคืนสิทธิ์ที่ถอนแล้ว

[กลับไปดูสถานะและขั้นถัดไป](../../HANDOFF.md)
