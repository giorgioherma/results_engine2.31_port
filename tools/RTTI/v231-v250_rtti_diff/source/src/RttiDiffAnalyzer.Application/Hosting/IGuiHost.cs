namespace RttiDiffAnalyzer.Application.Hosting;

public interface IGuiHost
{
    int Run();
}

public interface IGuiHostFactory
{
    IGuiHost Create();
}
