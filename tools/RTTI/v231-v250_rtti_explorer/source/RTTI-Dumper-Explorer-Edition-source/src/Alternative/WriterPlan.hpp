#pragma once

#include "Config.hpp"

#include <filesystem>
#include <string>
#include <vector>

namespace RTTIAlternative
{
struct WriterPlanEntry
{
    std::string id;
    std::filesystem::path relativeRoot;

    bool operator==(const WriterPlanEntry&) const = default;
};

std::vector<WriterPlanEntry> BuildWriterPlan(Profile aProfile);
} // namespace RTTIAlternative
