using Microsoft.AspNetCore.SignalR;

namespace TestCaseMS.Hubs;

public class TestingProgressHub : Hub
{
    // Clients connect here. Server pushes "ProgressUpdated" events to all clients.
    // No client-to-server methods needed.
}
