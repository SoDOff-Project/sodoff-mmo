using sodoffmmo.Core;

namespace sodoffmmo.Management;

// Tells the API server where the player is, so other players can visit them.
static class LocationReporter {
    private static readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromSeconds(3) };

    // room is null when player can't be visited
    public static async Task Report(int clientId, string token, string? zone, int? roomId) {
        try {
            Dictionary<string, string> data = new() {
                { "token", token },
                { "clientId", clientId.ToString() },
            };
            if (zone != null && roomId != null) {
                data.Add("zone", zone);
                data.Add("roomId", roomId.Value.ToString());
            }
            using var response = await httpClient.PostAsync($"{Configuration.ServerConfiguration.ApiUrl}/MMO/SetLocation", new FormUrlEncodedContent(data));
            if (!response.IsSuccessStatusCode)
                Console.WriteLine($"Location report failed IID: {clientId} - status code {(int)response.StatusCode}");
        } catch (Exception ex) {
            Console.WriteLine($"Location report failed IID: {clientId} - {ex.Message}");
        }
    }
}
