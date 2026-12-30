#pragma once

#include "Config.hpp"
#include "RuntimeTarget.hpp"

#include <nlohmann/json.hpp>

#include <cstdint>
#include <optional>
#include <stdexcept>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

namespace RTTIAlternative
{
inline constexpr std::uint32_t ManifestSchemaVersion = 1;
inline constexpr std::uint32_t IndexSchemaVersion = 1;
inline constexpr std::uint32_t CompletionMarkerSchemaVersion = 1;

struct RunRecord
{
    std::string id;
    std::string startedUtc;
    std::string completedUtc;
    std::uint64_t durationMilliseconds{};
    Profile profile{Profile::Full};
    bool prettyJson{true};
};

struct CountRecord
{
    std::uint64_t classes{};
    std::uint64_t enums{};
    std::uint64_t bitfields{};
    std::uint64_t globalFunctions{};
    std::uint64_t classFunctions{};
    std::uint64_t properties{};
};

struct FormatRecord
{
    std::string id;
    std::string status;
    std::uint64_t fileCount{};
    std::uint64_t totalBytes{};
};

struct ManifestDocument
{
    RuntimeTarget target;
    RunRecord run;
    CountRecord counts;
    std::vector<FormatRecord> formats;
    std::vector<Warning> warnings;
};

struct CompletionMarker
{
    std::string runId;
};

struct IndexEntity
{
    std::string id;
    std::string kind;
    std::string name;
    std::optional<std::string> parent;
    std::string documentPath;
    std::uint64_t propertyCount{};
    std::uint64_t functionCount{};
    std::uint64_t memberCount{};
    std::vector<std::string> referencedTypes;
};

struct IndexDocument
{
    std::string targetId;
    std::vector<IndexEntity> entities;

    IndexDocument() = default;
    IndexDocument(std::string_view aTargetId, std::vector<IndexEntity> aEntities)
        : targetId(aTargetId)
        , entities(std::move(aEntities))
    {
    }
};

class ContractError : public std::runtime_error
{
public:
    using std::runtime_error::runtime_error;
};

nlohmann::ordered_json ToJson(const ManifestDocument& aDocument);
nlohmann::ordered_json ToJson(const CompletionMarker& aMarker);
nlohmann::ordered_json ToJson(const IndexDocument& aDocument);
} // namespace RTTIAlternative
