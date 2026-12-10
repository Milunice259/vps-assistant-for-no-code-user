# Windows widget preview — kiểm chứng 2026-12-10

## Kết quả thực chạy trên B

- Windows build 26300, SDK .NET 10.0.404, Desktop Runtime 10 đã có sẵn. Publish win-x64 framework-dependent, không NuGet source/dependency mới: PASS, cuối cùng không warning/error.
- Chạy bằng tài khoản desktop interactive, RunLevel Limited: 13 nhóm `--self-test` PASS: URL HTTPS/IDN/IPv6, đường dẫn/normalization/userinfo bị từ chối, code/token format, snapshot/null/zero/version/duplicate bounds, freshness, pairing parser, generation fence, stream128KiB/cancel, geometry/settings, serialization, native Settings ShowDialog→Cancel, DPAPI CurrentUser corruption/roundtrip, private ACL.
- Chạy thử self-test qua SSH không qua được DPAPI (khác logon context); không làm yếu DPAPI. Kết quả cuối interactive đúng user ở trên, không thay bằng mock.
- Mở app không ghép nối trên desktop thật; cửa sổ/control UIA và screenshot cửa sổ riêng xác minh. Screenshot không có credential. Review ảnh: không bị cắt controls ở kích thước mặc định; chưa chứng minh mọi DPI/resize.
- Harness UIA InvokePattern bị chặn khi mở modal, và harness PostMessage không tìm thấy owned modal: không coi hai harness này là UI PASS. Kiểm thử native ShowDialog+PerformClick Cancel độc lập sau đó PASS. Không đóng app người dùng; chỉ dừng exact-owned test PID. Không task tự động hoặc test process còn lại.
- Review source độc lập không tìm thấy blocker cụ thể trong phạm vi đọc; không phải chứng nhận bảo mật toàn hệ thống.

## Bản chạy thử

Bản đã build nằm tại `D:\Tools\VpsControlWidget-Preview\VpsControlWidget.exe` trên B; chưa chạy thường trực, autorun mặc định tắt. Cần .NET Desktop Runtime 10 x64; B đã có. Không installer/service/Admin. Không có Authenticode, không gọi bản này là Windows release stable.

ZIP 108068 bytes, SHA256 `9840727aac71f114cff07d0400d4f64e75f46823ea2b35c679377c8e3a5f24b5`. Chứa EXE/DLL/deps/runtimeconfig, không credential, không debug symbols. Source/build bằng native SDK, không cross-build giả runtime.

## Còn cần nghiệm thu

- Ghép nối thật: tạo thiết bị Windows riêng scope tối thiểu tại https://vps.mywf.in → Settings → Mobile Devices; nhập root HTTPS và code vào widget. Không chia sẻ mã/token. Chưa tạo token production trong bước này.
- Native network auth/revoke/re-pair, restart phiên user, tray refresh/geometry/high-DPI/multi-monitor, chọn nhiều VPS và actual cached/error/offline UX chưa kiểm thử end-to-end. Parser/race tests không thay các cổng này.
- Tự khởi động HKCU Run là opt-in; chưa bật. Snapshots chỉ RAM; đóng app thì mất cache. Nền chỉ pha màu, chưa xuyên thấu desktop. Chưa auto-update, chưa bám lớp wallpaper/desktop shell.
- Thêm máy B vào danh sách server là phần hỗ trợ telemetry Windows riêng, không thuộc widget đọc snapshot này. Backend/Android/Traefik không thay đổi.
