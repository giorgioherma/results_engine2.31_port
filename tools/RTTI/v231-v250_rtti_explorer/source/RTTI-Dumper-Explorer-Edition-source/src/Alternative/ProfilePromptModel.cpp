#include "stdafx.hpp"
#include "ProfilePrompt.hpp"

namespace RTTIAlternative
{
int DefaultProfileButtonId(Profile aProfile)
{
    return aProfile == Profile::Explorer ? ExplorerProfileButtonId : FullProfileButtonId;
}
} // namespace RTTIAlternative
