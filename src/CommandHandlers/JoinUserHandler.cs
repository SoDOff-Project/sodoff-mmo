using System.Globalization;
using sodoffmmo.Attributes;
using sodoffmmo.Core;
using sodoffmmo.Data;

namespace sodoffmmo.CommandHandlers;

// join the room of another player (visit), client sends this after login to the zone of that player
[ExtensionCommandHandler("JU")]
class JoinUserHandler : CommandHandler
{
    public override Task Handle(Client client, NetworkObject receivedObject)
    {
        int targetId = Convert.ToInt32(receivedObject.Get<NetworkObject>("p").Get<object>("0"), CultureInfo.InvariantCulture);
        Room? room = Room.AllRooms().FirstOrDefault(r => r.CanVisit && r.Clients.Any(c => c.ClientID == targetId && c.PlayerData.ZoneName == client.PlayerData.ZoneName));

        // Without response the client shows an error after 10 seconds and returns to the previous zone.
        // Do not join the same room again: client repeats JU after each join when room id is not as expected.
        if (room != null && room != client.Room)
            client.SetRoom(room);
        return Task.CompletedTask;
    }
}
