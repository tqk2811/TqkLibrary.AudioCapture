using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TqkLibrary.AudioCapture.Enums;
using TqkLibrary.AudioCapture.Models;
using TqkLibrary.AudioCapture.Native;

namespace TqkLibrary.AudioCapture.Streams
{
    public class AudioCaptureStream : Stream
    {
        private IntPtr _ptrContext;
        /// <summary>
        /// Serializes native calls on <see cref="_ptrContext"/> so Dispose cannot free the context while Capture_Read runs on another thread.
        /// </summary>
        private readonly object _lock = new object();
        /// <summary>
        /// Set before taking <see cref="_lock"/> in Dispose so pending read loops exit without waiting.
        /// </summary>
        private volatile bool _disposed;
        public AudioFormat Format { get; }

        public AudioFormatTag FormatTag => Format.FormatTag;
        public int Channels => Format.Channels;
        public int SampleRate => Format.SampleRate;
        public int BitsPerSample => Format.BitsPerSample;

        internal AudioCaptureStream(IntPtr ptrContext)
        {
            if (ptrContext == IntPtr.Zero) throw new ArgumentNullException(nameof(ptrContext));
            _ptrContext = ptrContext;

            if (NativeMethods.Capture_GetFormat(_ptrContext, out uint formatTag, out uint channels, out uint sampleRate, out uint bitsPerSample))
            {
                Format = new AudioFormat
                {
                    FormatTag = (TqkLibrary.AudioCapture.Enums.AudioFormatTag)formatTag,
                    Channels = (int)channels,
                    SampleRate = (int)sampleRate,
                    BitsPerSample = (int)bitsPerSample
                };
            }
            else
            {
                throw new InvalidOperationException("Could not retrieve audio format from native capture context.");
            }
        }

        /// <summary>
        /// Stops capture and frees the native context when the caller forgot to Dispose; otherwise IAudioClient leaks and keeps capturing.
        /// </summary>
        ~AudioCaptureStream()
        {
            Dispose(false);
        }

        public override bool CanRead => !_disposed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        /// <summary>
        /// Poll interval used while waiting for the next WASAPI packet.
        /// </summary>
        private const int _pollIntervalMs = 1;

        /// <summary>
        /// Native Capture_Read result meaning capture stopped normally (not a device error).
        /// </summary>
        private const int _captureEnded = -1;

        /// <summary>
        /// Reads captured audio bytes. Blocks until at least one byte is available.
        /// Returns 0 only when capture has stopped (stream disposed, including a Dispose from another thread while waiting), following the <see cref="Stream"/> end-of-stream convention.
        /// </summary>
        /// <exception cref="IOException">The capture device failed (e.g. it was unplugged or invalidated); <see cref="Exception.HResult"/> carries the WASAPI HRESULT.</exception>
        public override int Read(byte[] buffer, int offset, int count)
        {
            ValidateReadArgs(buffer, offset, count);
            if (count == 0) return 0;

            byte[] target = offset == 0 ? buffer : new byte[count];
            while (true)
            {
                int read = TryReadNative(target, count);
                if (read != 0) return CompleteRead(read, target, buffer, offset);
                Thread.Sleep(_pollIntervalMs);
            }
        }

        /// <summary>
        /// Asynchronously reads captured audio bytes. Completes when at least one byte is available.
        /// Returns 0 only when capture has stopped (stream disposed).
        /// </summary>
        /// <exception cref="IOException">The capture device failed; <see cref="Exception.HResult"/> carries the WASAPI HRESULT.</exception>
        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            ValidateReadArgs(buffer, offset, count);
            cancellationToken.ThrowIfCancellationRequested();
            if (count == 0) return 0;

            byte[] target = offset == 0 ? buffer : new byte[count];
            while (true)
            {
                int read = TryReadNative(target, count);
                if (read != 0) return CompleteRead(read, target, buffer, offset);
                await Task.Delay(_pollIntervalMs, cancellationToken).ConfigureAwait(false);
            }
        }

        private void ValidateReadArgs(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(AudioCaptureStream));
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException();
        }

        /// <returns>Bytes read (&gt; 0), 0 when no data yet, -1 when capture ended, another negative value is a device HRESULT.</returns>
        private int TryReadNative(byte[] target, int count)
        {
            if (_disposed) return _captureEnded;
            // Capture_Read never blocks, so the lock is held only briefly; the poll wait happens outside it.
            lock (_lock)
            {
                IntPtr ctx = _ptrContext;
                if (_disposed || ctx == IntPtr.Zero) return _captureEnded;
                return NativeMethods.Capture_Read(ctx, target, count);
            }
        }

        private static int CompleteRead(int read, byte[] target, byte[] buffer, int offset)
        {
            if (read == _captureEnded) return 0;
            if (read < 0) throw new IOException($"Audio capture device failed (HRESULT 0x{read:X8}).", read);
            if (!ReferenceEquals(target, buffer)) Buffer.BlockCopy(target, 0, buffer, offset, read);
            return read;
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            _disposed = true;
            lock (_lock)
            {
                if (_ptrContext != IntPtr.Zero)
                {
                    NativeMethods.Capture_Stop(_ptrContext);
                    NativeMethods.Capture_Free(ref _ptrContext);
                    _ptrContext = IntPtr.Zero;
                }
            }
            base.Dispose(disposing);
        }
    }
}
