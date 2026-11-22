using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;

namespace LetsTalk.Hubs
{
    [Authorize]
    public class ChatHub : Hub
    {

    }
}
