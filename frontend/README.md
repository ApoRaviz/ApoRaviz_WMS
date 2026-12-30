# ApoRaviz WMS · Angular

[สถานะโครงการ](../docs/HANDOFF.md) · [โครงสร้าง Frontend](../docs/ARCHITECTURE.md#frontend) · [วิธีทดสอบระบบเดิม](../docs/MODULE1-TEST.md)

เปิด `http://localhost:4200/login` เพื่อให้ตรงกับ `APP_ORIGIN` ของระบบเดิม [proxy.conf.json](proxy.conf.json) ส่ง `/api` ไปที่ NestJS บน `127.0.0.1:3000` ตามเดิม [ชุดทดสอบ 0.2](../docs/qa/0.2-authentication-password.md) ตรวจ Login และเปลี่ยนรหัสกับ .NET แยกพอร์ตโดยไม่เปลี่ยน proxy นี้

## พัฒนาและทดสอบ

จากราก repository บน Windows ใช้ Node 24.21.0 ตาม [README](../README.md) เลือกคำสั่งให้ตรงกับงาน

```powershell
.\wms.cmd ci
.\wms.cmd run test:ci
.\wms.cmd run build
node scripts/check-layers.mjs --frontend
.\wms.cmd
```

เมื่อติดตั้ง Node ในระบบแล้ว ใช้ `npm ci`, `npm run test:ci`, `npm run build` หรือ `npm start` ใน `frontend/` ได้ การเปิด Angular อย่างเดียวใช้ตรวจหน้าจอได้ ส่วนการเข้าระบบต้องมี API เดิมบนฐานที่ตรวจสอบแล้ว

## ทดสอบผ่าน Edge ด้วย Playwright

[ตัวรันทดสอบ](../scripts/run-e2e.mjs) อ่าน `.env` ที่รากโครงการ ใช้ `TEST_DATABASE_URL` และอาจใช้ `DATABASE_URL` แทนเมื่อค่าว่าง ตรวจให้ชี้ฐานทดสอบที่แยกได้จริงก่อนเสมอ สคริปต์สร้างและลบ schema `test_browser_*` ของรอบนั้น

เตรียม dependencies ทั้งสองฝั่งและ build NestJS ด้วย `.\backend.cmd run build` เปิด Angular ที่ 4200 ติดตั้ง Microsoft Edge ไว้ และตรวจว่าพอร์ต 3000 ว่าง จึงรัน `.\e2e.cmd` จากรากโครงการในอีก Terminal ตัวรันจะเปิด API ทดสอบและปิดเองเมื่อจบ หากพอร์ตถูกใช้งาน ให้เลื่อนการทดสอบหรือจัดสภาพแวดล้อมแยก ห้ามหยุดบริการของผู้ใช้เอง
