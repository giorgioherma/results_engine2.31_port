#include "stdafx.hpp"
#include "WriterPlan.hpp"

#include <stdexcept>

namespace RTTIAlternative
{
std::vector<WriterPlanEntry> BuildWriterPlan(Profile aProfile)
{
    if (aProfile == Profile::Explorer)
        return {{"json", "json"}, {"rtti-index", "rtti-index.json"}};
    if (aProfile == Profile::Full)
        return {{"text", "text"},
                {"json", "json"},
                {"csharp", "csharp"},
                {"nativedb-json", std::filesystem::path("nativedb") / "json"},
                {"cpp", "cpp"},
                {"rtti-index", "rtti-index.json"}};
    throw std::invalid_argument("unknown RTTI Dumper Alternative profile");
}
} // namespace RTTIAlternative
