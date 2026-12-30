#include "stdafx.hpp"
#include "GamePaths.hpp"

#include <Windows.h>

#include <algorithm>
#include <cwchar>
#include <stdexcept>
#include <system_error>
#include <vector>

namespace RTTIAlternative
{
namespace
{
bool EqualsIgnoreCase(const std::wstring& aLeft, const wchar_t* aRight)
{
    return _wcsicmp(aLeft.c_str(), aRight) == 0;
}
} // namespace

std::filesystem::path ResolveGameRoot(const std::filesystem::path& aExecutablePath)
{
    if (!EqualsIgnoreCase(aExecutablePath.filename().wstring(), L"Cyberpunk2077.exe"))
        throw std::invalid_argument("expected Cyberpunk2077.exe");

    const auto x64Directory = aExecutablePath.parent_path();
    const auto binDirectory = x64Directory.parent_path();
    const auto gameRoot = binDirectory.parent_path();
    if (!EqualsIgnoreCase(x64Directory.filename().wstring(), L"x64") ||
        !EqualsIgnoreCase(binDirectory.filename().wstring(), L"bin") || gameRoot.empty())
    {
        throw std::invalid_argument("expected Cyberpunk2077.exe below bin/x64");
    }

    std::error_code error;
    const auto canonicalRoot = std::filesystem::weakly_canonical(gameRoot, error);
    if (error || canonicalRoot.empty())
        throw std::invalid_argument("unable to canonicalize game root");
    return canonicalRoot;
}

std::filesystem::path ResolveCurrentGameRoot()
{
    std::vector<wchar_t> buffer(260);
    for (;;)
    {
        SetLastError(ERROR_SUCCESS);
        const DWORD length = GetModuleFileNameW(nullptr, buffer.data(), static_cast<DWORD>(buffer.size()));
        if (length == 0)
            throw std::system_error(static_cast<int>(GetLastError()), std::system_category(),
                                    "GetModuleFileNameW failed");
        if (length < buffer.size())
            return ResolveGameRoot(std::filesystem::path(std::wstring(buffer.data(), length)));
        if (buffer.size() >= 32768)
            throw std::runtime_error("executable path exceeds the supported Windows path length");
        buffer.resize((std::min)(buffer.size() * 2, static_cast<std::size_t>(32768)));
    }
}
} // namespace RTTIAlternative
