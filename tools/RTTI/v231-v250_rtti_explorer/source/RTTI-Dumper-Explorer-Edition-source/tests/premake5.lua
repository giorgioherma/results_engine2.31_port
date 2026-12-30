project("RTTI.Dumper.Alternative.ContractTests")
    kind("ConsoleApp")
    language("C++")
    defines({ "RTTI_ALTERNATIVE_CONTRACT_TESTS" })
    targetdir(paths.build("tests"))
    includedirs({ paths.src(), paths.json("single_include"), paths.sdk("include") })
    files({
        "AlternativeContractTests.cpp",
        path.join(paths.src(), "Alternative/Config.cpp"),
        path.join(paths.src(), "Alternative/Config.hpp"),
        path.join(paths.src(), "Alternative/Contracts.cpp"),
        path.join(paths.src(), "Alternative/Contracts.hpp"),
        path.join(paths.src(), "Alternative/DumpRunner.cpp"),
        path.join(paths.src(), "Alternative/DumpRunner.hpp"),
        path.join(paths.src(), "Alternative/GamePaths.cpp"),
        path.join(paths.src(), "Alternative/GamePaths.hpp"),
        path.join(paths.src(), "Alternative/IndexBuilder.cpp"),
        path.join(paths.src(), "Alternative/IndexBuilder.hpp"),
        path.join(paths.src(), "Alternative/IndexWriter.cpp"),
        path.join(paths.src(), "Alternative/IndexWriter.hpp"),
        path.join(paths.src(), "Alternative/ProfileSelection.cpp"),
        path.join(paths.src(), "Alternative/ProfileSelection.hpp"),
        path.join(paths.src(), "Alternative/ProfilePrompt.hpp"),
        path.join(paths.src(), "Alternative/ProfilePromptModel.cpp"),
        path.join(paths.src(), "Alternative/ProfilePromptVisual.cpp"),
        path.join(paths.src(), "Alternative/ProfilePromptVisual.hpp"),
        path.join(paths.src(), "Alternative/RunSession.cpp"),
        path.join(paths.src(), "Alternative/RunSession.hpp"),
        path.join(paths.src(), "Alternative/WriterPlan.cpp"),
        path.join(paths.src(), "Alternative/WriterPlan.hpp"),
        path.join(paths.src(), "Writers/CheckedFile.cpp"),
        path.join(paths.src(), "Writers/CheckedFile.hpp"),
        path.join(paths.src(), "Writers/WolvenKitWriter.hpp"),
        path.join(paths.src(), "Utils.cpp"),
        path.join(paths.src(), "Utils.hpp")
    })
