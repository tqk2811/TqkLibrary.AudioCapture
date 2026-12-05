#pragma once
#include "pch.h"

enum class AudioFormatTag : int {
    PCM = 1,          // WAVE_FORMAT_PCM
    IEEE_FLOAT = 3    // WAVE_FORMAT_IEEE_FLOAT
};

struct CaptureContext {
    Microsoft::WRL::ComPtr<IAudioClient> pAudioClient;
    Microsoft::WRL::ComPtr<IAudioCaptureClient> pCaptureClient;
    WAVEFORMATEX* pFormat = nullptr;
    UINT32 frameCount = 0;
    bool isCapturing = false;
    // Bytes of the last WASAPI packet that did not fit into the caller's buffer.
    // IAudioCaptureClient::ReleaseBuffer only accepts the whole packet or 0 frames,
    // so the remainder is kept here and returned first by the next Capture_Read.
    std::vector<BYTE> pending;
    size_t pendingOffset = 0;

    ~CaptureContext() {
        if (pFormat) CoTaskMemFree(pFormat);
    }
};

extern "C" {
    __declspec(dllexport) void* Capture_StartEndpoint(const wchar_t* deviceId, int formatTag, int channels, int sampleRate, int bitsPerSample);
    __declspec(dllexport) void* Capture_StartProcess(int processId, int formatTag, int channels, int sampleRate, int bitsPerSample);
    __declspec(dllexport) bool  Capture_GetFormat(void* ctx, unsigned int* formatTag, unsigned int* channels, unsigned int* sampleRate, unsigned int* bitsPerSample);
    __declspec(dllexport) int   Capture_Read(void* ctx, unsigned char* buffer, int bufferSize);
    __declspec(dllexport) void  Capture_Stop(void* ctx);
    __declspec(dllexport) void  Capture_Free(void** ctx);
}
