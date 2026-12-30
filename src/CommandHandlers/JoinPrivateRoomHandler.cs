using sodoffmmo.Attributes;
using sodoffmmo.Core;
using sodoffmmo.Data;

namespace sodoffmmo.CommandHandlers;

[ExtensionCommandHandler("JO")]
class JoinPrivateRoomHandler : CommandHandler
{
    public override Task Handle(Client client, NetworkObject receivedObject)
    {
        var p = receivedObject.Get<NetworkObject>("p");
        string ownerId = p.Get<string>("0");
        string roomName = p.Get<string>("rn") + "_" + ownerId;
        Room room = Room.GetOrAdd(roomName, autoRemove: true);
        if (room.RoomVariables.Length == 0) // visitors joining via JU get the owner (e.g. of the farm) from this variable
            room.RoomVariables.Add(NetworkArray.VlElement("OID", ownerId));
        client.SetRoom(room);
        return Task.CompletedTask;
    }
}
