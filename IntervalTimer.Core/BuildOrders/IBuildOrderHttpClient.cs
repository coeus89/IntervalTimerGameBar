using System.Threading.Tasks;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>HTTP GET seam so build loading can be tested without the network.</summary>
    public interface IBuildOrderHttpClient
    {
        Task<string> GetStringAsync(string url);
    }
}
