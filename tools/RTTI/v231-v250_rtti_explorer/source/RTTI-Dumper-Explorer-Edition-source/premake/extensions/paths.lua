local m = {}

local currentDir = os.getcwd();
function m.root()
    return path.getdirectory(path.getdirectory(currentDir));
end

function m.build(path1, ...)
    return path.join(_OPTIONS["output-root"], "%{cfg.buildcfg:lower()}", path1, ...)
end

function m.sdk(path1, ...)
    return path.join(_OPTIONS["red4ext-sdk-root"], path1, ...)
end

function m.json(path1, ...)
    return path.join(_OPTIONS["json-root"], path1, ...)
end

function m.src()
    return path.join(m.root(), "src")
end

function m.tests()
    return path.join(m.root(), "tests")
end

return m
