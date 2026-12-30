#include "stdafx.hpp"
#include "IndexWriter.hpp"

#include <RED4ext/RTTITypes.hpp>

#include <bit>
#include <fstream>
#include <set>
#include <stdexcept>
#include <unordered_set>

namespace RTTIAlternative
{
namespace
{
void CollectLeafReference(RED4ext::rtti::IType* aType, std::set<std::string>& aReferences,
                          std::unordered_set<RED4ext::rtti::IType*>& aVisited)
{
    if (!aType || !aVisited.insert(aType).second)
        return;

    using RED4ext::rtti::ERTTIType;
    switch (aType->GetType())
    {
    case ERTTIType::Class:
    case ERTTIType::Enum:
    case ERTTIType::BitField:
        aReferences.insert(aType->GetName().ToString());
        return;
    case ERTTIType::Array:
    case ERTTIType::StaticArray:
    case ERTTIType::NativeArray:
    case ERTTIType::FixedArray:
        CollectLeafReference(static_cast<RED4ext::CRTTIBaseArrayType*>(aType)->innerType, aReferences, aVisited);
        return;
    case ERTTIType::Pointer:
        CollectLeafReference(static_cast<RED4ext::CRTTIPointerType*>(aType)->innerType, aReferences, aVisited);
        return;
    case ERTTIType::ScriptReference:
        CollectLeafReference(static_cast<RED4ext::CRTTIScriptReferenceType*>(aType)->innerType, aReferences, aVisited);
        return;
    case ERTTIType::Handle:
        CollectLeafReference(static_cast<RED4ext::CRTTIHandleType*>(aType)->innerType, aReferences, aVisited);
        return;
    case ERTTIType::WeakHandle:
        CollectLeafReference(static_cast<RED4ext::CRTTIWeakHandleType*>(aType)->innerType, aReferences, aVisited);
        return;
    case ERTTIType::ResourceReference:
        CollectLeafReference(static_cast<RED4ext::CRTTIResourceReferenceType*>(aType)->innerType, aReferences, aVisited);
        return;
    case ERTTIType::ResourceAsyncReference:
        CollectLeafReference(static_cast<RED4ext::CRTTIResourceAsyncReferenceType*>(aType)->innerType, aReferences, aVisited);
        return;
    case ERTTIType::LegacySingleChannelCurve:
        CollectLeafReference(static_cast<RED4ext::CRTTILegacySingleChannelCurveType*>(aType)->curveType, aReferences,
                             aVisited);
        return;
    default:
        return;
    }
}

void CollectPropertyReference(RED4ext::CProperty* aProperty, std::set<std::string>& aReferences)
{
    if (!aProperty)
        return;
    std::unordered_set<RED4ext::rtti::IType*> visited;
    CollectLeafReference(aProperty->type, aReferences, visited);
}

std::vector<std::string> CollectClassReferences(const ::Class& aClass)
{
    std::set<std::string> references;
    for (auto* property : aClass.props)
        CollectPropertyReference(property, references);
    for (auto* function : aClass.funcs)
    {
        if (!function)
            continue;
        CollectPropertyReference(function->returnType, references);
        for (auto* parameter : function->params)
            CollectPropertyReference(parameter, references);
    }
    return {references.begin(), references.end()};
}
} // namespace

IndexWriter::IndexWriter(std::filesystem::path aRunRoot, std::string aTargetId, bool aPrettyJson)
    : m_runRoot(std::move(aRunRoot))
    , m_targetId(std::move(aTargetId))
    , m_prettyJson(aPrettyJson)
{
}

void IndexWriter::Write(Global& aGlobal)
{
    m_counts.globalFunctions = static_cast<std::uint64_t>(aGlobal.funcs.size());
}

void IndexWriter::Write(std::shared_ptr<::Class> aClass)
{
    if (!aClass)
        throw ContractError("null class passed to index writer");
    const std::string name = aClass->name.ToString();
    std::optional<std::string> parent;
    if (aClass->parent)
        parent = aClass->parent->name.ToString();
    const auto properties = static_cast<std::uint64_t>(aClass->props.size());
    const auto functions = static_cast<std::uint64_t>(aClass->funcs.size());
    m_builder.Add({"class:" + name, "class", name, std::move(parent), "json/classes/" + name + ".json",
                   properties, functions, 0, CollectClassReferences(*aClass)});
    ++m_counts.classes;
    m_counts.properties += properties;
    m_counts.classFunctions += functions;
}

void IndexWriter::Write(std::shared_ptr<::Enum> aEnum)
{
    if (!aEnum)
        throw ContractError("null enum passed to index writer");
    const std::string name = aEnum->name.ToString();
    m_builder.Add({"enum:" + name, "enum", name, std::nullopt, "json/enums/" + name + ".json", 0, 0,
                   static_cast<std::uint64_t>(aEnum->enumerators.size()), {}});
    ++m_counts.enums;
}

void IndexWriter::Write(std::shared_ptr<::BitField> aBit)
{
    if (!aBit)
        throw ContractError("null bitfield passed to index writer");
    const std::string name = aBit->name.ToString();
    m_builder.Add({"bitfield:" + name, "bitfield", name, std::nullopt, "json/bitfields/" + name + ".json", 0, 0,
                   static_cast<std::uint64_t>(std::popcount(aBit->validBits)), {}});
    ++m_counts.bitfields;
}

void IndexWriter::Flush()
{
    if (m_flushed)
        throw std::logic_error("index writer was flushed more than once");
    const auto path = m_runRoot / "rtti-index.json";
    if (std::filesystem::exists(path))
        throw std::runtime_error("refusing to overwrite rtti-index.json");
    std::ofstream stream(path, std::ios::binary);
    if (!stream)
        throw std::runtime_error("unable to create rtti-index.json");
    stream << ToJson(m_builder.Build(m_targetId)).dump(m_prettyJson ? 2 : -1) << '\n';
    stream.flush();
    if (!stream)
        throw std::runtime_error("unable to flush rtti-index.json");
    stream.close();
    if (!stream)
        throw std::runtime_error("unable to close rtti-index.json");
    m_flushed = true;
}

DumpCounts IndexWriter::Counts() const
{
    return m_counts;
}
} // namespace RTTIAlternative
