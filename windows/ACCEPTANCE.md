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

## Kiểm thử thật bổ sung và ghép nối — 2026-12-10

- Đã dùng đăng nhập lưu trong vault, tạo thiết bị thử chỉ scope `local`, chạy đúng DLL preview trên Windows B trong phiên desktop thường. Driver riêng gọi các handler/control thật bằng reflection; không thay HTTP/parser bằng mock và không thêm API đặc biệt vào app.
- 14 check end-to-end PASS: pair/snapshot thật; xóa mã khỏi textbox; CPU/RAM/disk/timestamp render; DPAPI không lưu bearer plaintext; config không có bearer; lưu theme sáng/topmost/chọn VPS; thu khay; chờ hơn 60 giây nhận refresh thật khi ẩn; mở lại; đóng/mở app khôi phục DPAPI, dữ liệu và geometry; bật/tắt HKCU autorun đúng readback rồi khôi phục trạng thái ban đầu; thu hồi trả 401 và xóa credential trên đĩa/các hàng hiển thị.
- Thiết bị thử đã thu hồi/xóa qua API và xác minh không còn record. Sau đó ghép thiết bị riêng `Windows B desktop widget`, scope `local`, bằng handler app thật và mở EXE thường trực. Đã xác minh record active/paired, snapshot có số liệu và thời điểm thật; app đang chạy bằng user desktop. Không đưa token/mã lên GitHub/chat.
- Screenshot UI đã ghép nối có metric/timestamp, không lộ secret; review không thấy cắt control ở500×600. Worker heartbeat mới và snapshot nguồn kiểm tra read-only. QA task/process/source/cache được dọn; giữ app người dùng, cấu hình và DPAPI.
- Bật/tắt autorun đã thử nhưng trạng thái cuối là tắt; chưa thực hiện reboot/logoff để không gián đoạn máy. Native API/UI test không thay cho reboot, sleep/resume hoặc mọi DPI/màn hình. RAM snapshot lúc kiểm tra khoảng79MB, CPU tích lũy khoảng0,47s; không coi là benchmark dài hạn.

## Còn cần nghiệm thu

- Đã ghép nối và chạy thật như phần bổ sung trên. Còn nhiều VPS (hiện tài khoản chỉ có local), high-DPI/multi-monitor, mất mạng kéo dài/TLS lỗi, sleep/resume, đăng xuất/khởi động lại Windows và mọi đường UIA chưa nghiệm thu end-to-end. Parser/race tests không thay các cổng này.
- Tự khởi động HKCU Run là opt-in; chưa bật. Snapshots chỉ RAM; đóng app thì mất cache. Nền chỉ pha màu, chưa xuyên thấu desktop. Chưa auto-update, chưa bám lớp wallpaper/desktop shell.
- Thêm máy B vào danh sách server là phần hỗ trợ telemetry Windows riêng, không thuộc widget đọc snapshot này. Backend/Android/Traefik không thay đổi.
