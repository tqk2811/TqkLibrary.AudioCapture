# Backlog TqkLibrary.AudioCapture

Mục `[Cao]` xếp đầu. Xử lý xong mục nào thì xoá mục đó trong cùng commit với bản sửa.

### [Thấp] Lớp public `BaseAudioNative` không được dùng

- **Vấn đề**: `BaseAudioNative` (kèm delegate `ReleaseNative`) là lớp public có finalizer nhưng không lớp nào kế thừa. Rò context khi quên `Dispose` đã được chặn bằng finalizer riêng của `AudioCaptureStream`.
- **Vị trí**: `TqkLibrary.AudioCapture/BaseAudioNative.cs:8-64`.
- **Vì sao**: code chết trong API công khai; xoá là breaking change nên cần user quyết (xoá ở bản major, hoặc đánh `[Obsolete]` trước).
- **Ngày ghi**: 2026-12-06.

### [Thấp] Đọc bằng polling thay vì event-driven

- **Vấn đề**: `AudioCaptureStream.Read/ReadAsync` poll `Capture_Read` bằng `Thread.Sleep(1)`/`Task.Delay(1)` (thực tế ~15.6ms mỗi lần), tốn CPU wakeup và phải bù bằng buffer WASAPI 200ms.
- **Vị trí**: `TqkLibrary.AudioCapture/Streams/AudioCaptureStream.cs:81,101`, `TqkLibrary.AudioCapture.Native/AudioCapture.cpp:111,188`.
- **Vì sao**: nên chuyển sang `AUDCLNT_STREAMFLAGS_EVENTCALLBACK` + `IAudioClient::SetEventHandle` để chờ event thay vì poll. Lưu ý: loopback (`AUDCLNT_STREAMFLAGS_LOOPBACK`) kèm event callback chỉ được hỗ trợ từ Windows 10 1703; bản cũ hơn phải giữ polling làm đường dự phòng.
- **Ngày ghi**: 2026-12-06.

### [Thấp] `CoInitializeEx` mỗi lần gọi mà không `CoUninitialize`

- **Vấn đề**: `EnsureCoInitialized` được gọi ở đầu mọi hàm Create/Start, nhưng không có lần `CoUninitialize` tương ứng (`CoUninitializeIfStarted` không được dùng).
- **Vị trí**: `TqkLibrary.AudioCapture.Native/COMHelper.h:4-12`.
- **Vì sao**: số lần init của COM trên thread cứ tăng mãi; đồng thời thread của caller bị âm thầm biến thành MTA, có thể làm hỏng code COM STA mà caller định khởi tạo sau đó.
- **Ngày ghi**: 2026-11-30.

### [Thấp] Chưa có test tự động

- **Vấn đề**: repo chỉ có `ConsoleTest` tương tác bằng menu, không có project test.
- **Vị trí**: `ConsoleTest/Program.cs`.
- **Vì sao**: các lỗi ở trên (cắt gói, trả 0, marshal `bool`) đều test được bằng một test đọc vài giây từ endpoint mặc định.
- **Ngày ghi**: 2026-11-30.
