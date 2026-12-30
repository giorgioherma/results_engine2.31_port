project("RTTI.Dumper.Alternative")
    targetdir(paths.build())
    targetname(rttiArtifactBaseName)

    kind("SharedLib")
    language("C++")
    pchheader("stdafx.hpp")
    pchsource("stdafx.cpp")

    includedirs(
    {
        ".",
        paths.json("single_include"),
        paths.sdk("include")
    })

    files(
    {
        "**.cpp",
        "**.hpp"
    })
