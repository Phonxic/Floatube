#define UNICODE
#define _UNICODE
#include <windows.h>
#include <wchar.h>
int WINAPI wWinMain(HINSTANCE instance, HINSTANCE previous, PWSTR arguments, int show) {
    wchar_t root[32768], target[32768], command[32768];
    if (!GetModuleFileNameW(NULL, root, 32768)) return 1;
    wchar_t *slash = wcsrchr(root, L'\\');
    if (!slash) return 1;
    *slash = 0;
    if (swprintf_s(target, 32768, L"%s\\程式檔案\\Floatube.exe", root) < 0 ||
        swprintf_s(command, 32768, L"\"%s\" %s", target, arguments) < 0) return 1;
    if (GetFileAttributesW(target) == INVALID_FILE_ATTRIBUTES) {
        MessageBoxW(NULL, L"請先完整解壓縮 ZIP，並保留旁邊的「程式檔案」資料夾。", L"Floatube", MB_OK | MB_ICONERROR);
        return 1;
    }
    wchar_t working[32768]; wcscpy_s(working, 32768, target); *wcsrchr(working, L'\\') = 0;
    STARTUPINFOW startup = {0}; startup.cb = sizeof(startup);
    PROCESS_INFORMATION process = {0};
    if (!CreateProcessW(target, command, NULL, NULL, FALSE, 0, NULL, working, &startup, &process)) {
        MessageBoxW(NULL, L"Floatube 啟動失敗，請確認程式資料夾完整且可寫入。", L"Floatube", MB_OK | MB_ICONERROR);
        return 1;
    }
    CloseHandle(process.hThread); WaitForSingleObject(process.hProcess, INFINITE);
    DWORD code = 1; GetExitCodeProcess(process.hProcess, &code); CloseHandle(process.hProcess);
    return (int)code;
}
