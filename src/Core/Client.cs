using sodoffmmo.Data;
using sodoffmmo.Management;
using System;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

namespace sodoffmmo.Core;
public class Client {
    static int id;
    static object lck = new();

    public int ClientID { get; private set; }
    public PlayerData PlayerData { get; set; } = new();
    public Room? Room { get; private set; }
    public bool OldApi { get; set; } = false;
    public bool TempMuted { get; set; } = false;

    private readonly Socket socket;
    SocketBuffer socketBuffer = new();
    private volatile bool scheduledDisconnect = false;
    private readonly object clientLock = new();
    private Task locationReport = Task.CompletedTask;
    private bool locationReported = false;

    public Client(Socket clientSocket) {
        socket = clientSocket;
        lock (lck) {
            ClientID = ++id;
        }
    }

    public async Task Receive() {
        byte[] buffer = new byte[2048];
        int len = await socket.ReceiveAsync(buffer, SocketFlags.None);
        if (len == 0)
            throw new SocketException();
        socketBuffer.Write(buffer, len);
    }

    public bool TryGetNextPacket(out NetworkPacket packet) {
        return socketBuffer.ReadPacket(out packet);
    }

    public void Send(NetworkPacket packet) {
        try {
            socket.Send(packet.SendData);
        } catch (SocketException) {
            ScheduleDisconnect();
        }
    }

    public void SetRoom(Room? room) {
        lock(clientLock) {
            // set variable player data as not valid, but do not reset all player data
            PlayerData.IsValid = false;

            if (Room != null) {
                Console.WriteLine($"Leave room: {Room.Name} (id={Room.Id}, size={Room.ClientsCount}) IID: {ClientID}");
                Room.RemoveClient(this);

                NetworkObject data = new();
                data.Add("r", Room.Id);
                data.Add("u", ClientID);
                Room.Send(NetworkObject.WrapObject(0, 1004, data).Serialize());
            }

            // set new room (null when SetRoom is used as LeaveRoom)
            Room = room;

            if (Room != null) {
                Console.WriteLine($"Join room: {Room.Name} RoomID (id={Room.Id}, size={Room.ClientsCount}) IID: {ClientID}");
                Room.AddClient(this);

                Send(Room.SubscribeRoom());
                if (Room.Name != "LIMBO") UpdatePlayerUserVariables(); // do not update user vars if room is limbo
            }

            // room was changed, so visitors need the new location
            ReportLocation();
        }
    }

    // tells the API server where this player is, or that player can't be visited anymore
    private void ReportLocation() {
        bool canVisit = Room != null && Room.CanVisit && !string.IsNullOrEmpty(PlayerData.ZoneName);
        // nothing to report: no location to remove, no API server or client without valid token
        if ((!canVisit && !locationReported) || string.IsNullOrEmpty(Configuration.ServerConfiguration.ApiUrl) || !Guid.TryParse(PlayerData.UNToken, out _))
            return;
        locationReported = canVisit;

        // send in background, but keep the order
        string token = PlayerData.UNToken;
        string? zone = canVisit ? PlayerData.ZoneName : null;
        int? roomId = canVisit ? Room!.Id : null;
        locationReport = locationReport.ContinueWith(_ => LocationReporter.Report(ClientID, token, zone, roomId)).Unwrap();
    }

    private void UpdatePlayerUserVariables() {
        foreach (Client c in Room.Clients) {
            NetworkObject cmd = new();
            NetworkObject obj = new();
            cmd.Add("c", "SUV");
            if (OldApi) {
                obj.Add("MID", c.ClientID.ToString());
            } else {
                obj.Add("MID", c.ClientID);
            }
            cmd.Add("p", obj);
            Send(NetworkObject.WrapObject(1, 13, cmd).Serialize());
        }
    }

    public void SendSUV(NetworkArray vl, NetworkObject data) {
        NetworkObject data2 = new();
        data2.Add("u", ClientID);
        data2.Add("vl", vl);
        NetworkPacket packet = NetworkObject.WrapObject(0, 12, data2).Serialize();
        Room.Send(packet);

        NetworkObject cmd = new();
        cmd.Add("c", "SUV");
        NetworkArray arr = new();
        if (OldApi) {
            data.Add("MID", ClientID.ToString());
        } else {
            data.Add("MID", ClientID);
        }
        data.Add("RID", Room.Id.ToString());
        arr.Add(data);
        NetworkObject container = new();
        container.Add("arr", arr);
        cmd.Add("p", container);
        packet = NetworkObject.WrapObject(1, 13, cmd).Serialize();
        Room.Send(packet, this);
    }

    public void Disconnect() {
        try {
            socket.Shutdown(SocketShutdown.Both);
        } finally {
            socket.Close();
        }
    }

    public void ScheduleDisconnect() {
        if (Room != null) {
            // quiet remove from room (to avoid issues in Room.Send)
            //  - do not change Room value here
            //  - full remove will be will take place Server.HandleClient (before real disconnected)
            Room.RemoveClient(this);
        }
        scheduledDisconnect = true;
    }

    public bool Connected {
        get {
            return socket.Connected && !scheduledDisconnect;
        }
    }
}
