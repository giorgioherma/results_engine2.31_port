#pragma once

#include <filesystem>

namespace RTTIAlternative
{
std::filesystem::path ResolveGameRoot(const std::filesystem::path& aExecutablePath);
std::filesystem::path ResolveCurrentGameRoot();
} // namespace RTTIAlternative
