#include "stdafx.hpp"
#include "IndexBuilder.hpp"

#include <Windows.h>

#include <algorithm>
#include <array>
#include <cctype>
#include <unordered_set>

namespace RTTIAlternative
{
namespace
{
std::wstring Utf8ToWide(const std::string& aValue)
{
    if (aValue.empty())
        return {};
    const int length = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, aValue.data(), static_cast<int>(aValue.size()),
                                           nullptr, 0);
    if (length <= 0)
        throw ContractError("entity text is not valid UTF-8");
    std::wstring result(static_cast<std::size_t>(length), L'\0');
    if (MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, aValue.data(), static_cast<int>(aValue.size()), result.data(),
                            length) != length)
        throw ContractError("entity text conversion failed");
    return result;
}

bool WindowsPathEquals(const std::string& aLeft, const std::string& aRight)
{
    const auto left = Utf8ToWide(aLeft);
    const auto right = Utf8ToWide(aRight);
    return CompareStringOrdinal(left.data(), static_cast<int>(left.size()), right.data(), static_cast<int>(right.size()),
                                TRUE) == CSTR_EQUAL;
}

std::string UpperAscii(std::string aValue)
{
    std::transform(aValue.begin(), aValue.end(), aValue.begin(), [](unsigned char value) {
        return static_cast<char>(std::toupper(value));
    });
    return aValue;
}

void ValidateWindowsFileStem(const std::string& aName)
{
    if (aName.empty() || aName == "." || aName == ".." || aName.back() == '.' || aName.back() == ' ')
        throw ContractError("entity name is not a valid Windows filename");
    static constexpr std::string_view invalid = "<>:\"/\\|?*";
    for (const unsigned char value : aName)
    {
        if (value < 32 || invalid.find(static_cast<char>(value)) != std::string_view::npos)
            throw ContractError("entity name contains an invalid Windows filename character");
    }
    const auto dot = aName.find('.');
    const auto base = UpperAscii(aName.substr(0, dot));
    static const std::unordered_set<std::string> reserved = {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"};
    if (reserved.contains(base))
        throw ContractError("entity name is a reserved Windows filename");
    (void)Utf8ToWide(aName);
}

std::string ExpectedDocumentPath(const IndexEntity& aEntity)
{
    if (aEntity.kind == "class")
        return "json/classes/" + aEntity.name + ".json";
    if (aEntity.kind == "enum")
        return "json/enums/" + aEntity.name + ".json";
    if (aEntity.kind == "bitfield")
        return "json/bitfields/" + aEntity.name + ".json";
    throw ContractError("unsupported index entity kind");
}
} // namespace

void IndexBuilder::Add(IndexEntity aEntity)
{
    ValidateWindowsFileStem(aEntity.name);
    if (aEntity.id != aEntity.kind + ":" + aEntity.name)
        throw ContractError("entity id must preserve <kind>:<exact-name>");
    const auto expectedPath = ExpectedDocumentPath(aEntity);
    if (aEntity.documentPath != expectedPath)
        throw ContractError("entity documentPath does not match the legacy JSON path");

    for (const auto& existing : m_entities)
    {
        if (existing.id == aEntity.id)
            throw ContractError("duplicate entity id");
        if (WindowsPathEquals(existing.documentPath, aEntity.documentPath))
            throw ContractError("entity document paths collide under Windows ordinal-ignore-case rules");
    }

    std::sort(aEntity.referencedTypes.begin(), aEntity.referencedTypes.end());
    aEntity.referencedTypes.erase(std::unique(aEntity.referencedTypes.begin(), aEntity.referencedTypes.end()),
                                  aEntity.referencedTypes.end());
    m_entities.push_back(std::move(aEntity));
}

IndexDocument IndexBuilder::Build(std::string aTargetId) const
{
    if (aTargetId.empty())
        throw ContractError("target id is empty");
    auto entities = m_entities;
    std::sort(entities.begin(), entities.end(), [](const auto& aLeft, const auto& aRight) { return aLeft.id < aRight.id; });
    return IndexDocument{aTargetId, std::move(entities)};
}
} // namespace RTTIAlternative
