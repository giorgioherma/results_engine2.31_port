#pragma once

#include "ProfileSelection.hpp"

namespace RTTIAlternative
{
inline constexpr int ExplorerProfileButtonId = 1001;
inline constexpr int FullProfileButtonId = 1002;

int DefaultProfileButtonId(Profile aProfile);
ProfileChoice PromptForProfile(Profile aDefaultProfile);
} // namespace RTTIAlternative
