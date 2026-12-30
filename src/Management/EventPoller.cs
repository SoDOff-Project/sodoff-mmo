using System.Net.Http.Json;
using sodoffmmo.Core;

namespace sodoffmmo.Management;

// Gets events for connected players (e.g. new clan invite) from the API server.
static class EventPoller {
    private record PlayerEvent(Guid Token, string[] Data);

    // API server limits number of values in a single form
    private const int MaxTokensInRequest = 500;
    private static readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromSeconds(5) };

    public static async Task Run() {
        if (string.IsNullOrEmpty(Configuration.ServerConfiguration.ApiUrl))
            return;

        bool failed = false;
        while (true) {
            await Task.Delay(2000);
            try {
                await Poll();
                failed = false;
            } catch (Exception ex) {
                if (!failed) // do not repeat every 2 seconds
                    Console.WriteLine($"Getting player events failed: {ex.Message}");
                failed = true;
            }
        }
    }

    private static async Task Poll() {
        // the same token can be used by more than one connection (e.g. after reconnect), so send to all of them
        ILookup<Guid, Client> clients = Room.AllRooms().SelectMany(r => r.Clients)
            .Where(c => Guid.TryParse(c.PlayerData.UNToken, out _))
            .ToLookup(c => Guid.Parse(c.PlayerData.UNToken));

        foreach (Guid[] tokens in clients.Select(g => g.Key).Chunk(MaxTokensInRequest)) {
            var content = new FormUrlEncodedContent(tokens.Select(t => KeyValuePair.Create("token", t.ToString())));
            using var response = await httpClient.PostAsync($"{Configuration.ServerConfiguration.ApiUrl}/MMO/GetEvents", content);
            response.EnsureSuccessStatusCode();

            foreach (PlayerEvent e in await response.Content.ReadFromJsonAsync<List<PlayerEvent>>() ?? new())
                foreach (Client client in clients[e.Token])
                    // first element is the command name (e.g. SPMN: read the message queue again)
                    client.Send(Utils.ArrNetworkPacket(e.Data, e.Data[0]));
        }
    }
}
