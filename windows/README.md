# VPS Control — widget Windows 1.0.0

## Bản stable một file

Tải asset `VpsControlWidget.exe` (Windows x64, version1.0.0) từ release `windows-v1.0.0`. Chỉ cần một EXE, không DLL/JSON kèm theo, không nhúng runtime. Windows x64 cần **.NET Desktop Runtime 10 x64**; nếu thiếu, apphost Microsoft báo thiếu framework và dẫn đến trang tải chính thức (không tự cài). B đã thử giả lập runtime thiếu bằng DOTNET_ROOT riêng, không thay runtime hệ thống. Có thể cài thủ công tại https://dotnet.microsoft.com/en-us/download/dotnet/10.0 (Desktop Runtime, Windows x64).

Thoát app cũ trước khi thay EXE, giữ cùng tài khoản và `%LOCALAPPDATA%\VpsControlWidget` để giữ pairing/cấu hình. Không gỡ app/xóa data. Có thể giữ tên `VpsControlWidget.exe` và đường dẫn cũ để shortcut/autorun không đổi. Không cần 3 file DLL/deps/runtimeconfig cũ sau khi đã xác nhận bản đơn chạy; không xóa file ứng dụng khác.

Bản này chưa ký Authenticode: Windows/SmartScreen có thể cảnh báo Unknown publisher; không phải installer tự nâng quyền. SHA-256 công khai trong release để đối chiếu. Không dùng khóa Android làm chứng thư ký Windows. Stable packaging không chứng minh mọi phiên bản Windows/DPI/GPU/sleep/reboot đã nghiệm thu.

Build: `powershell -File .\publish.ps1` với SDK .NET10; output phải đúng một EXE. Không bật self-contained, trimming/ReadyToRun/compression để giảm rủi ro và không nhúng runtime. NuGet có thể tải build-tool chính thức lúc publish; không có package runtime bên thứ ba.

## Lịch sử preview (đã thay thế bởi bản một file)

Ứng dụng desktop WinForms nhỏ, đổi kích thước được, chạy bằng tài khoản Windows thường. Chỉ đọc Mobile API hiện có; **không sửa backend/Android, không cài service, không cần admin hay dịch vụ trả phí**.

**Trạng thái:** preview đã build native trên B bằng SDK10.0.404, 13 nhóm self-test và14 kiểm tra ghép nối/HTTP/UI/DPAPI/tray/persistence/thu hồi thực PASS. Đã ghép thiết bị riêng trên B và để EXE chạy; xem [ACCEPTANCE.md](ACCEPTANCE.md) về bằng chứng và giới hạn. Chưa phải installer/release stable có Authenticode; sleep/reboot, nhiều màn hình/DPI và nhiều VPS còn chưa nghiệm thu. Trên B không cần tải/cài lại: mở `D:\Tools\VpsControlWidget-Preview\VpsControlWidget.exe`. Máy khác tải ZIP trong `artifacts/`, giải nén đủ các file, cần .NET Desktop Runtime10 x64 và ghép nối riêng; DPAPI không chuyển pairing giữa máy/tài khoản.

## Build trên Windows có SDK .NET 10

Trong PowerShell, tại thư mục `windows`:

```powershell
dotnet --version  # máy kiểm thử đã có SDK 10.0.404
dotnet build .\VpsControlWidget.csproj -c Release
.\bin\Release\net10.0-windows\VpsControlWidget.exe
```

Không có `PackageReference`, không cần NuGet bên thứ ba. Project dùng `net10.0-windows`, `UseWindowsForms=true`, `WinExe`, framework-dependent, manifest `asInvoker`. Cần Windows 10/11 hỗ trợ .NET 10 và **.NET Desktop Runtime 10** đúng kiến trúc (SDK trên máy build đã có runtime). Không tự cài runtime hay yêu cầu nâng quyền. Để chuyển sang máy khác có runtime, chép **toàn bộ** thư mục output, không chỉ `.exe`. Có thể tạo output framework-dependent riêng bằng SDK đã cài:

```powershell
dotnet publish .\VpsControlWidget.csproj -c Release --self-contained false -o .\publish
```

Không có updater/download/installer V1. Chỉ thay output khi ứng dụng đã thoát. Chỉ thêm updater khi có nhu cầu phát hành thật, quy trình ký/xác minh artifact và phục hồi phiên bản lỗi.

## Ghép nối và dùng

1. Trong web panel, vào **Settings → Mobile Devices**, chọn phạm vi VPS rồi tạo mã một lần (5 phút).
2. Mở widget, nhập **HTTPS origin** của panel, ví dụ `https://panel.example.com` hoặc `https://[2001:db8::1]:8443`. Không nhập đường dẫn, tài khoản, query hay fragment. IDN được chuyển sang ASCII; dấu `/` cuối được chấp nhận. TLS dùng trust store hệ điều hành; không có bỏ qua kiểm tra certificate.
3. Dán nguyên dạng mã `mp1_…`, chọn **Ghép nối**. Mã là ô che ký tự và được xóa ngay khi bắt đầu yêu cầu; không hiện token, không in request/exception nhạy cảm.
4. **Cài đặt** chọn một/nhiều VPS hoặc tất cả VPS được phép. Chọn Theo Windows/Sáng/Tối,8 màu nhấn có mẫu màu, độ đục toàn cửa sổ70–100%, luôn ở trên cùng và refresh15/30/60 giây hoặc3/5 phút. Chọn VPS chỉ lọc hiển thị, không mở rộng quyền Mobile API.
5. **Thu khay** hoặc minimize để ẩn; khay vẫn cập nhật khi máy thức. Nhấp đúp icon để mở lại. Nút X hoặc **Thoát** trong menu khay đóng hẳn và hủy yêu cầu đang chạy.
6. **Mở cùng Windows** mặc định tắt; nếu bật, chỉ ghi `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\VpsControlWidget` trỏ vào apphost `.exe`. Không dùng scheduled task/service. Tắt tùy chọn trước khi xóa/chuyển thư mục ứng dụng.
7. Nhấp phải widget hoặc biểu tượng khay → **Ngắt kết nối** xóa ghép nối trên máy này; không thu hồi thiết bị trên panel. Muốn thu hồi token ở server, dùng Mobile Devices trên panel. Widget không gọi API quản trị/thu hồi.

**Giao diện:** cửa sổ không thanh tiêu đề; kéo vùng trống đầu để di chuyển, kéo cạnh/góc để resize. Windows11 có thể bo góc bằng DWM; Windows cũ có thể giữ góc vuông. Độ đục70–100% áp dụng toàn cửa sổ, kể cả chữ, không phải acrylic/mica hay lớp wallpaper. Mặc định100% để dễ đọc; ghép nối/cấu hình cũ được giữ.

## Ý nghĩa số liệu

- **Online/Offline/Chưa rõ/Đã tắt giám sát/Dữ liệu cũ** theo trường state của snapshot và độ mới của Mobile API. Lỗi mạng của widget **không** đồng nghĩa VPS offline.
- CPU/RAM/ổ đĩa `null` là **— (chưa rõ)**, không phải 0%. Giá trị 0 thật được giữ nguyên. Chỉ hiển thị số khi trạng thái còn `online`; trạng thái khác luôn ẩn số.
- Ngưỡng cũ: `max(180000, (intervalSeconds + 125) * 1000)` mili giây, dấu so sánh `>` như backend. Worker tắt/mất kết nối, dữ liệu quá hạn hoặc đồng hồ máy lùi quá 60 giây so với generatedAt làm dữ liệu cũ; disabled vẫn disabled, không có observedAt thì unknown. Không tự nâng state stale/offline thành online.
- Có thời điểm quan sát từng VPS. Danh sách owner-draw có các thanh CPU/RAM/disk và chuỗi accessible đầy đủ qua `ToString`, dùng phím mũi tên đọc từng hàng. Không chỉ dựa vào màu.
- Timer WinForms chọn **15/30/60 giây hoặc180/300 giây**, mặc định60 giây, một yêu cầu tại một thời điểm, timeout toàn yêu cầu **15 giây** gồm đọc body. Không retry dồn, không chạy service, không đánh thức máy. Sau sleep lịch có thể trễ; không bù hàng loạt.
- `ponytail:` snapshot/cache chỉ ở RAM, không giữ lịch sử/biểu đồ thời gian hay số cũ 24 giờ kiểu Android. Khởi động lại phải lấy snapshot mới; tránh ghi dữ liệu giám sát nhạy cảm ra đĩa. V1 dùng thanh hiện tại, không dựng lịch sử giả.

## Ranh giới bảo mật / lưu trữ

Chỉ hai endpoint: `POST /api/mobile/v1/pair` với `{code}` và `GET /api/mobile/v1/snapshot` với Bearer. Không cookies/Origin, không gửi default Windows credentials, không follow redirect, không custom TLS trust. Mỗi body được kiểm soát theo **byte thực đọc ≤128 KiB**, không chỉ Content-Length; parser kiểm tra version/time/count/ID/state/percent/duplicate. HTTP errors không được đưa body thô lên màn hình/log.

`%LOCALAPPDATA%\VpsControlWidget`:

- `credential.dpapi`: toàn bộ origin/token/expiry mã hóa bằng P/Invoke `CryptProtectData` / `CryptUnprotectData`, **CurrentUser**, UI forbidden, không LOCAL_MACHINE; không có token trong JSON cài đặt.
- `settings.json`: giao diện/chọn VPS/vị trí-kích thước; không có code/token/snapshot.
- Directory và file tạo với owner/current-user-only DACL, chặn inheritance và từ chối reparse point ở target. Ghi file tạm private rồi đổi tên trong cùng directory. Nếu không thiết lập được ACL, ứng dụng không mở kho. Đây không phải ranh giới chống malware cùng tài khoản hay administrator; không có secure-delete vật lý. Chuỗi token trong managed memory không thể hứa zeroize tuyệt đối.

401/403: tăng generation, xóa session/snapshot đang hiển thị, đóng dialog cài đặt có tên VPS, dừng timer, hủy request, xóa credential và yêu cầu ghép lại. Generation fence bảo vệ cả kết quả ghép nối và snapshot; response cũ không khôi phục phiên đã ngắt. Nếu Windows từ chối xóa credential (khóa tệp/quyền bị đổi), UI báo rõ lỗi: sửa quyền/xóa tệp mã hóa trước khi mở lại, đồng thời thu hồi thiết bị trên panel. Không hứa xóa đĩa khi hệ điều hành từ chối.

## Kiểm thử offline thật trên Windows

`--self-test` chạy validator/parser/freshness/display/generation/bounded stream/geometry/settings và DPAPI native roundtrip + dữ liệu hỏng. **Không network, không registry write, không tạo Store, không đọc/ghi credential hay config thật**. Output duy nhất là result mới, owner-owned, current-user-only ACL. Đường dẫn phải tuyệt đối, directory đã tồn tại thuộc người đang chạy, không junction/reparse ancestor và nằm ngoài directory app data. File tồn tại làm test từ chối ghi đè. WinExe không cần console: dùng exit code và JSON.

```powershell
$dir = Join-Path $env:USERPROFILE ('vps-widget-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$result = Join-Path $dir 'result.json'
$exe = (Resolve-Path '.\bin\Release\net10.0-windows\VpsControlWidget.exe').Path
$p = Start-Process -FilePath $exe -ArgumentList @('--self-test', '--result', ('"' + $result + '"')) -Wait -PassThru
$p.ExitCode
Get-Content -LiteralPath $result
```

Thành công: exit `0`, JSON `success:true`, `failed:null`, `passed` chứa tên kiểm tra. Lỗi: exit `1`, `failed` là tên static, không có secret/exception dump. Lỗi setup trước khi tạo result an toàn sẽ không sinh file. Để xác minh chống overwrite: chạy lại cùng đường dẫn phải exit 1 và giữ nguyên result. Không đổi tên một tệp credential thật thành result để thử.

**Còn phải nghiệm thu Windows:** build không lỗi, self-test, DPAPI/ACL đọc bằng tài khoản thường; UI 100/150/200% DPI, Narrator/keyboard, cửa sổ nhỏ và nhiều màn hình; ghép mã thử của thiết bị riêng, một/nhiều VPS, null/zero/stale/offline, mất mạng, 401/403 lúc đang mở Settings, disconnect khi request còn chờ, tray ẩn vẫn refresh, đóng app không còn icon/request, autorun bật/tắt và geometry ngoài màn hình. Self-test không chứng minh TLS/redirect/HTTP end-to-end hay UX native; không dùng thông tin production trong test offline.

## Source và đối chiếu contract

- `Program.cs`: form, danh sách owner-draw, khay, cài đặt/autorun; commit state trên UI thread.
- `Core.cs`: native API, parser/policy, generation state, DPAPI và file ACL.
- `SelfTest.cs`: một entry kiểm thử runnable, dùng chính logic production, fixture tổng hợp trong RAM.
- `VpsControlWidget.csproj`, `app.manifest`: framework-dependent WinForms không nâng quyền.

Contract được đọc từ `../src/lib/mobile-{devices,snapshot-read,snapshot-view,http}.ts`, hai `../src/app/api/mobile/v1/{pair,snapshot}/route.ts` và Android `Api.java`, `Snapshot.java`, `Store.java`, `Policy.java`. Windows giữ freshness theo API, nhưng chủ động không tái dùng persisted cache/cached-metrics của Android. Không thay đổi dịch vụ hiện có.
