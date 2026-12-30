#include "stdafx.hpp"
#include "Contracts.hpp"

#include <algorithm>
#include <array>
#include <regex>
#include <tuple>
#include <unordered_set>

namespace RTTIAlternative
{
namespace
{
constexpr std::size_t MaximumContractStringBytes = 4096;
constexpr std::size_t MaximumWarningMessageBytes = 256;
constexpr std::size_t MaximumWarningCodeBytes = 128;
const std::array<std::string_view, 6> FormatOrder = {"text", "json", "csharp", "nativedb-json", "cpp",
                                                     "rtti-index"};

void RequireString(std::string_view aValue, std::string_view aField, std::size_t aMaximum = MaximumContractStringBytes)
{
    if (aValue.empty() || aValue.size() > aMaximum)
        throw ContractError(std::string(aField) + " is empty or exceeds its byte bound");
}

void RequireTimestamp(const std::string& aValue, std::string_view aField)
{
    RequireString(aValue, aField);
    static const std::regex utcPattern(R"(^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?Z$)");
    if (!std::regex_match(aValue, utcPattern))
        throw ContractError(std::string(aField) + " is not an RFC-3339 UTC timestamp");
}

std::string_view ProfileName(Profile aProfile)
{
    switch (aProfile)
    {
    case Profile::Full:
        return "full";
    case Profile::Explorer:
        return "explorer";
    }
    throw ContractError("unknown profile enum value");
}

std::size_t FormatRank(std::string_view aId)
{
    const auto iterator = std::find(FormatOrder.begin(), FormatOrder.end(), aId);
    if (iterator == FormatOrder.end())
        throw ContractError("unknown format id: " + std::string(aId));
    return static_cast<std::size_t>(std::distance(FormatOrder.begin(), iterator));
}

nlohmann::ordered_json SerializeWarning(const Warning& aWarning)
{
    RequireString(aWarning.code, "warning.code", MaximumWarningCodeBytes);
    RequireString(aWarning.message, "warning.message", MaximumWarningMessageBytes);
    return {{"code", aWarning.code}, {"message", aWarning.message}};
}

nlohmann::ordered_json SerializeEntity(const IndexEntity& aEntity)
{
    RequireString(aEntity.id, "entity.id");
    RequireString(aEntity.kind, "entity.kind");
    RequireString(aEntity.name, "entity.name");
    RequireString(aEntity.documentPath, "entity.documentPath");
    if (aEntity.kind != "class" && aEntity.kind != "enum" && aEntity.kind != "bitfield")
        throw ContractError("unsupported entity kind");
    if (aEntity.id != aEntity.kind + ":" + aEntity.name)
        throw ContractError("entity id must be <kind>:<exact-name>");
    if (aEntity.parent)
        RequireString(*aEntity.parent, "entity.parent");

    auto references = aEntity.referencedTypes;
    for (const auto& reference : references)
        RequireString(reference, "entity.referencedTypes[]");
    std::sort(references.begin(), references.end());
    references.erase(std::unique(references.begin(), references.end()), references.end());

    nlohmann::ordered_json parent = nullptr;
    if (aEntity.parent)
        parent = *aEntity.parent;
    return {{"id", aEntity.id},
            {"kind", aEntity.kind},
            {"name", aEntity.name},
            {"parent", parent},
            {"documentPath", aEntity.documentPath},
            {"propertyCount", aEntity.propertyCount},
            {"functionCount", aEntity.functionCount},
            {"memberCount", aEntity.memberCount},
            {"referencedTypes", references}};
}
} // namespace

nlohmann::ordered_json ToJson(const ManifestDocument& aDocument)
{
    RequireString(aDocument.target.id, "target.id");
    RequireString(aDocument.target.gameVersion, "target.gameVersion");
    RequireString(aDocument.target.red4extVersion, "target.red4extVersion");
    RequireString(aDocument.target.sdkCommit, "target.sdkCommit");
    RequireString(aDocument.run.id, "run.id");
    RequireTimestamp(aDocument.run.startedUtc, "run.startedUtc");
    RequireTimestamp(aDocument.run.completedUtc, "run.completedUtc");

    auto formats = aDocument.formats;
    std::unordered_set<std::string> formatIds;
    for (const auto& format : formats)
    {
        RequireString(format.id, "format.id");
        (void)FormatRank(format.id);
        if (format.status != "complete")
            throw ContractError("complete manifest contains a non-complete format");
        if (!formatIds.insert(format.id).second)
            throw ContractError("duplicate format id");
    }
    std::sort(formats.begin(), formats.end(), [](const auto& aLeft, const auto& aRight) {
        return FormatRank(aLeft.id) < FormatRank(aRight.id);
    });

    auto warnings = aDocument.warnings;
    std::sort(warnings.begin(), warnings.end(), [](const auto& aLeft, const auto& aRight) {
        return std::tie(aLeft.code, aLeft.message) < std::tie(aRight.code, aRight.message);
    });

    nlohmann::ordered_json serializedFormats = nlohmann::ordered_json::array();
    for (const auto& format : formats)
        serializedFormats.push_back({{"id", format.id}, {"status", format.status},
                                     {"fileCount", format.fileCount}, {"totalBytes", format.totalBytes}});
    nlohmann::ordered_json serializedWarnings = nlohmann::ordered_json::array();
    for (const auto& warning : warnings)
        serializedWarnings.push_back(SerializeWarning(warning));

    return {{"schemaVersion", ManifestSchemaVersion},
            {"product", {{"name", ProductName}, {"version", ProductVersion}}},
            {"target", {{"id", aDocument.target.id}, {"gameVersion", aDocument.target.gameVersion},
                        {"red4extVersion", aDocument.target.red4extVersion}, {"sdkCommit", aDocument.target.sdkCommit}}},
            {"run", {{"id", aDocument.run.id}, {"startedUtc", aDocument.run.startedUtc},
                     {"completedUtc", aDocument.run.completedUtc},
                     {"durationMilliseconds", aDocument.run.durationMilliseconds},
                     {"profile", ProfileName(aDocument.run.profile)}, {"prettyJson", aDocument.run.prettyJson},
                     {"status", "complete"}}},
            {"schemas", {{"index", IndexSchemaVersion}}},
            {"counts", {{"classes", aDocument.counts.classes}, {"enums", aDocument.counts.enums},
                        {"bitfields", aDocument.counts.bitfields},
                        {"globalFunctions", aDocument.counts.globalFunctions},
                        {"classFunctions", aDocument.counts.classFunctions},
                        {"properties", aDocument.counts.properties}}},
            {"formats", serializedFormats},
            {"warnings", serializedWarnings}};
}

nlohmann::ordered_json ToJson(const CompletionMarker& aMarker)
{
    RequireString(aMarker.runId, "runId");
    return {{"schemaVersion", CompletionMarkerSchemaVersion},
            {"runId", aMarker.runId},
            {"manifestSchemaVersion", ManifestSchemaVersion}};
}

nlohmann::ordered_json ToJson(const IndexDocument& aDocument)
{
    RequireString(aDocument.targetId, "targetId");
    auto entities = aDocument.entities;
    std::sort(entities.begin(), entities.end(), [](const auto& aLeft, const auto& aRight) { return aLeft.id < aRight.id; });
    for (std::size_t index = 1; index < entities.size(); ++index)
    {
        if (entities[index - 1].id == entities[index].id)
            throw ContractError("duplicate index entity id");
    }
    nlohmann::ordered_json serializedEntities = nlohmann::ordered_json::array();
    for (const auto& entity : entities)
        serializedEntities.push_back(SerializeEntity(entity));
    return {{"schemaVersion", IndexSchemaVersion},
            {"generator", {{"name", ProductName}, {"version", ProductVersion}}},
            {"targetId", aDocument.targetId},
            {"entityCount", static_cast<std::uint64_t>(entities.size())},
            {"entities", serializedEntities}};
}
} // namespace RTTIAlternative
