// Runs before .NET is available. The working directory is NSIS's private plugin directory.
#define _WIN32_WINNT 0x0601
#include <windows.h>
#include <winhttp.h>
#include <wincrypt.h>
#include <stdio.h>

#define EXPECTED_SHA256 "0A3A390C47E639D0F7FC65B21195FEE6B7F65B066F80F70C60FAB191D14B7E40"
#define RUNTIME_BYTES 121346568u
static BYTE buffer[65536];

int WINAPI WinMain(HINSTANCE instance, HINSTANCE prev, LPSTR args, int show)
{
    HINTERNET session = NULL, server = NULL, request = NULL;
    HCRYPTPROV provider = 0;
    HCRYPTHASH hash = 0;
    HANDLE file = INVALID_HANDLE_VALUE;
    DWORD tls = WINHTTP_FLAG_SECURE_PROTOCOL_TLS1_2;
    DWORD status, size = sizeof(status), count, written, total = 0;
    BYTE digest[32];
    char hex[65];
    int result = 1;
    session = WinHttpOpen(L"MacPort Setup", WINHTTP_ACCESS_TYPE_DEFAULT_PROXY,
                          WINHTTP_NO_PROXY_NAME, WINHTTP_NO_PROXY_BYPASS, 0);
    if (!session || !WinHttpSetTimeouts(session, 15000, 15000, 30000, 60000) ||
        !WinHttpSetOption(session, WINHTTP_OPTION_SECURE_PROTOCOLS, &tls, sizeof(tls))) goto done;
    server = WinHttpConnect(session, L"download.microsoft.com", INTERNET_DEFAULT_HTTPS_PORT, 0);
    if (!server) goto done;
    request = WinHttpOpenRequest(server, L"GET",
        L"/download/f/3/a/f3a6af84-da23-40a5-8d1c-49cc10c8e76f/NDP48-x86-x64-AllOS-ENU.exe",
        NULL, WINHTTP_NO_REFERER, WINHTTP_DEFAULT_ACCEPT_TYPES, WINHTTP_FLAG_SECURE);
    if (!request || !WinHttpSendRequest(request, NULL, 0, NULL, 0, 0, 0) ||
        !WinHttpReceiveResponse(request, NULL) ||
        !WinHttpQueryHeaders(request, WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER,
                             NULL, &status, &size, NULL) || status != 200) goto done;

    result = 3;
    if (!CryptAcquireContextW(&provider, NULL, NULL, PROV_RSA_AES, CRYPT_VERIFYCONTEXT) ||
        !CryptCreateHash(provider, CALG_SHA_256, 0, 0, &hash)) goto done;
    file = CreateFileW(L"ndp48.exe", GENERIC_WRITE, 0, NULL, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, NULL);
    if (file == INVALID_HANDLE_VALUE) goto done;
    for (;;) {
        result = 1;
        if (!WinHttpReadData(request, buffer, sizeof(buffer), &count)) goto done;
        if (!count) break;
        result = 2;
        if (count > RUNTIME_BYTES - total) goto done;
        result = 3;
        if (!WriteFile(file, buffer, count, &written, NULL) || written != count ||
            !CryptHashData(hash, buffer, count, 0)) goto done;
        total += count;
    }
    size = sizeof(digest);
    result = 2;
    if (total != RUNTIME_BYTES || !CryptGetHashParam(hash, HP_HASHVAL, digest, &size, 0) ||
        size != sizeof(digest)) goto done;
    for (unsigned i = 0; i < size; i++) sprintf(hex + 2*i, "%02X", digest[i]);
    if (!strcmp(hex, EXPECTED_SHA256)) result = 0;
done:
    if (file != INVALID_HANDLE_VALUE) {
        if (!CloseHandle(file)) result = 3;
        if (result) DeleteFileW(L"ndp48.exe");
    }
    if (hash) CryptDestroyHash(hash);
    if (provider) CryptReleaseContext(provider, 0);
    if (request) WinHttpCloseHandle(request);
    if (server) WinHttpCloseHandle(server);
    if (session) WinHttpCloseHandle(session);
    return result;
}
