# Backlog TqkLibrary.AudioCapture

Mục `[Cao]` xếp đầu. Xử lý xong mục nào thì xoá mục đó trong cùng commit với bản sửa.

### [Vừa] Kiểu trả về `bool` của C++ marshal sai sang C#

- **Vấn đề**: các hàm native trả `bool` C++ (1 byte, nằm ở `AL`), nhưng `DllImport` mặc định marshal `bool` là `BOOL` Win32 4 byte (đọc cả `EAX`). Ba byte trên có thể là rác nên có lúc `false` thành `true`.
- **Vị trí**: `TqkLibrary.AudioCapture/Native/NativeMethods.Capture.cs:15`, `TqkLibrary.AudioCapture/Native/NativeMethods.Endpoints.cs:17,20`, `TqkLibrary.AudioCapture/Native/NativeMethods.Sessions.cs:15,18`; khai báo native ở `TqkLibrary.AudioCapture.Native/AudioCapture.h:24`.
- **Vì sao**: `Capture_GetFormat` trả sai thì đọc các giá trị `out` chưa gán; hàm `Get*Id/Name` trả sai thì đọc buffer cũ của phần tử trước. Sửa bằng `[return: MarshalAs(UnmanagedType.I1)]` hoặc đổi native sang `BOOL`.
- **Ngày ghi**: 2026-11-30.

### [Vừa] `AudioCaptureStream` không có finalizer

- **Vấn đề**: stream giữ `IntPtr` native nhưng không có finalizer hay `SafeHandle`, nên quên `Dispose` là rò `IAudioClient` (và capture vẫn chạy). Lớp `BaseAudioNative` có finalizer nhưng không được lớp nào dùng. (Phần đua Dispose/Read đã sửa bằng lock.)
- **Vị trí**: `TqkLibrary.AudioCapture/Streams/AudioCaptureStream.cs:11`, `TqkLibrary.AudioCapture/BaseAudioNative.cs:9-64`.
- **Vì sao**: rò tài nguyên native và capture chạy ngầm khi caller quên `Dispose`. Nên thêm finalizer/`SafeHandle`, và xoá/dùng lại `BaseAudioNative`.
- **Ngày ghi**: 2026-11-30.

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

### [Thấp] Rò chuỗi `GetDisplayName` khi chuỗi rỗng

- **Vấn đề**: `CoTaskMemFree(pwszDisplayName)` chỉ được gọi khi chuỗi khác rỗng; với chuỗi rỗng (thường gặp) thì bộ nhớ đã cấp không được giải phóng.
- **Vị trí**: `TqkLibrary.AudioCapture.Native/AudioSessionEnum.cpp:48-51`.
- **Vì sao**: mỗi lần liệt kê session lại rò một ít bộ nhớ.
- **Ngày ghi**: 2026-11-30.

### [Thấp] Chưa có test tự động

- **Vấn đề**: repo chỉ có `ConsoleTest` tương tác bằng menu, không có project test.
- **Vị trí**: `ConsoleTest/Program.cs`.
- **Vì sao**: các lỗi ở trên (cắt gói, trả 0, marshal `bool`) đều test được bằng một test đọc vài giây từ endpoint mặc định.
- **Ngày ghi**: 2026-11-30.
