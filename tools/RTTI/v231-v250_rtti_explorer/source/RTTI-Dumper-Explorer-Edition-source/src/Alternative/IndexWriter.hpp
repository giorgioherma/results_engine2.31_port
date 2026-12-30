#pragma once

#include "IndexBuilder.hpp"
#include "../Writers/IWriter.hpp"

#include <filesystem>
#include <string>

namespace RTTIAlternative
{
using DumpCounts = CountRecord;

class IndexWriter : public IWriter
{
public:
    IndexWriter(std::filesystem::path aRunRoot, std::string aTargetId, bool aPrettyJson);

    void Write(Global& aGlobal) override;
    void Write(std::shared_ptr<::Class> aClass) override;
    void Write(std::shared_ptr<::Enum> aEnum) override;
    void Write(std::shared_ptr<::BitField> aBit) override;
    void Flush() override;

    DumpCounts Counts() const;

private:
    std::filesystem::path m_runRoot;
    std::string m_targetId;
    bool m_prettyJson;
    bool m_flushed{false};
    IndexBuilder m_builder;
    DumpCounts m_counts;
};
} // namespace RTTIAlternative
