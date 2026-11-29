using System.Threading.Tasks;

public interface IEpisodeNodeRunner
{
    bool IsRunning { get; }

    Task StopAsync();

    Task RunNodeAsync(string nodeName);
}
