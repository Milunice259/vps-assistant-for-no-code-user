# Windows widget — kiểm chứng

## Stable 1.0.0 single-file framework-dependent

- PublishSingleFile=true,SelfContained=false,win-x64,version1.0.0; không runtime/trim/ReadyToRun/compression, không đổi app logic/config/pairing. Publish native SDK10.0.404 trên B chỉ tạo1EXE271575bytes SHA256 `4ac9ac751ba398ad748df45dc365917efa0d51750c1983323c5a3e1d6c4cb7ab`.
- Exact standalone EXE15selftest groups PASS trong user desktop; folder chứa đúng1file, thực tế HTTPS/local snapshot UIA+close/reopen, credential ciphertext nguyên byte PASS. Không dùng DLL cũ để chứng minh single-file.
- Runtime-missing rehearsal: DOTNET_ROOT riêng chứa hostfxr chính thức, không sửa/gỡ runtime hệ thống. Apphost từ chối launch khi không có frameworks; khi có marker NETCore nhưng thiếu Desktop, báo đúng Microsoft.WindowsDesktop.App10.0.0x64 và link Microsoft. GUI bị tắt riêng cho test để đọc stderr; chưa bấm UI tải/cài runtime trên máy thật thiếu .NET.
- Bản không Authenticode; Unknown publisher/SmartScreen có thể xuất hiện. Không mua chứng thư hay dùng khóa Android sai mục đích. Không tự install runtime, không backend/Traefik thay đổi. Stable packaging không thay các giới hạn DPI/GPU/sleep/reboot/multiserver đang mở.


## Settings cùng ngôn ngữ widget — 2026-12-11

- Bỏ titlebar/tab/dropdown cũ. Settings dùng chung Theme/surface/accent với widget: navigation dạng pill, theme3ô,8swatch có tên/tooltips, độ đục±, refresh5ô và toggle cho topmost/autorun/all-scope. Giữ native Button/CheckBox keyboard/focus/accessibility, không dependency mới; không thay API/DPAPI/config schema.
- Build native0warning,15selftest groups PASS. 24 lần mở Settings trên B user thường qua control thật:23Save+1Cancel,52assertions PASS gồm các trang/theme/palette/opacity/refresh, owner không xuất hiện thick frame, Cancel giữ60s, credential nguyên byte và reopen HTTPS. Không phải52test suites hoặc chứng minh mọi DPI.
- Review ảnh thật dark/light và behavior; phát hiện scrollbar chèn mép ở lượt đầu, chỉnh gutter/height rồi chụp lại. Ảnh final440×520 đủ controls/footer, không scrollbar/clipping; không lấy ảnh thiết kế thay thực thi.
- ZIP119727bytes SHA256 `7240b6e2abe667a92d1b544ab78b87c870e3803db89da94498352030b05cd6dd`. B đã thay bản chạy và giữ pairing; máy Owner khác cần thay đủ4file khi app đã thoát. Vẫn preview chưa installer/Authenticode/singleEXE.
- Không kết luận đã hết mọi lag của máy Owner; không reboot/sleep/multimonitor trong phạm vi này. Cleanup B bắt buộc trước báo xong, chỉ giữ actual app+1previous/userdata và receipt gọn ngoài B.

## Settings/theme và viền sau lưu — 2026-12-11

- Bỏ WS_THICKFRAME/caption và dialog-modal opacity transition: apply style sau khi dialog đã dispose; conditional opacity/timer/theme, cache/dispose font. Native resize hit-test giữ nguyên. Không cần minimize để reset frame. Theo Windows/Sáng/Tối,8 màu có swatch; Settings3tab gọn, theme fields đồng nhất. Legacy Dark/config/pairing giữ nguyên.
- Final native build0warning/error và15nhóm selftest PASS. Paired same-user B so sánh old/new48lần Save,opacity70/85/100%,8palette,theme modes: candidate không có thick-frame style sau mọi save; screenshot sau48save không có viền xám/clipping; readback system theme và native notification PASS; restart HTTPS/pairing nguyên ciphertext. Thử theme chỉ đọc registry+notification, không đổi theme toàn Windows.
- Đo trong harness cùng máy: save median old167,85ms/new167,96ms (gồm timerdriver150ms);50input probes0,436/0,263ms;120move/repaint CPU281/375ms. Không đủ bằng chứng giảm CPU drag hay tái hiện độ chậm nghiêm trọng của Owner. Sau GC24→48saves: old GDI63→64/private40,7→37,4MB;new70→72/private34,6→32,3MB, không tăng tuyến tính; GC chỉ trong QA không đưa vào app. Không gọi đây là benchmark dài hạn hay hết mọi lag/compositor GPU.
- ZIP117808bytes SHA256 `4d37a423b9b6f7ee8c36c9f6eb32589501181acca216128aa777c551870e2214`. B cập nhật đường dẫn cũ, không xóa config; máy khác thoát app rồi thay đủ4file. Chưa merge/release stable. Owner cần thử lại lỗi viền/lag trên chính máy đang gặp.
- QA processes/tasks/build/source/cache/screenshots trên B phải dọn và xác minh trước closeout; giữ app hiện tại+1previous usable và user state. Không backend/proxy changes.

## Redesign borderless — 2026-12-11

- Tham khảo Microsoft Windows Design principles/spacing/DWM; dùng lại WinForms, không thêm package/framework. Widget không titlebar, drag vùng đầu, native resize edges/corners, icon có tooltip/accessible name, card số lớn/bars/status/timestamp, sáng/tối/3 màu và opacity70–100% toàn cửa sổ. DWM bo góc tùy OS; không wallpaper pin.
- Native publish0warning/error trên B. 14 nhóm selftest PASS bao gồm normalize refresh và backward-compatible JSON. 15 kiểm tra mới trên exact DLL và credential B đã có PASS: native borderless, HTTPS snapshot thật, save/timer15/30/60/180/300, actual15s refresh và hidden30s refresh, native hit-test cạnh trái, opacity85%, Cancel không lưu, tray mở lại, close/reopen giữ refresh/ghép nối, ciphertext DPAPI nguyên byte. Live B cập nhật tại đường dẫn cũ; binary trước giữ riêng, không sửa backend/Android.
- Ảnh PrintWindow của harness ban đầu bị clip khi resize cùng tick dù child bounds đúng; đã chụp lại sau Update bằng native DrawToBitmap. Review ảnh đầy đủ360×280 đủ header icons,3metric,timestamp/footer; không gọi ảnh lỗi là acceptance. Settings có scroll với nút Save/Cancel cố định; các control refresh được kiểm qua handler thực, chưa tuyên bố mọi đường scroll/UIA đã pass.
- Snapshot refresh nhanh chỉ đọc API hiện có; không tăng tần suất collector. Khi dữ liệu quá hạn, timer freshness5s đổi stale/hide số mà không network. Refresh không overlap, timeout15s.
- Gói mới113974bytes SHA256 `77f0dab78fdf0ace37918c34b88ecfba4fd505df930dccf028663b4cc4e395d3`. Thoát app rồi giải nén thay đủ4file tại cùng đường dẫn. Không xóa LocalAppData; không cần pair lại trên cùng user/máy. Vẫn cần DesktopRuntime10, chưa installer/single EXE/update/Authenticode.
- Giới hạn sleep/reboot/multi-monitor/DPI/multi-VPS và lỗi mạng dài giữ nguyên. Autorun không tự bật, cấu hình đã có được giữ. Opacity ảnh light chụp100% để đọc rõ; runtime85% được assert thực.

## Lịch sử bản đầu — 2026-12-10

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
