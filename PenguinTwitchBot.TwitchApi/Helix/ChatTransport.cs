using PenguinTwitchBot.TwitchApi.Models.Chat;
using System.Text.Json.Serialization;

namespace PenguinTwitchBot.TwitchApi.Helix;

public sealed class ChatTransport : IChatTransport
{
    private readonly IHttpClientFactory _httpClientFactory;

    public ChatTransport(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public async Task<SendChatMessageResponse> SendChatMessageAsync(string clientId, string? accessToken, SendChatMessageRequest request)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, accessToken);
        using var message = new HttpRequestMessage(HttpMethod.Post, "chat/messages")
        {
            Content = HelixJson.CreateJsonContent(new SendChatMessageRequestBody(
                BroadcasterId: request.BroadcasterId,
                SenderId: request.SenderId,
                Message: request.Message,
                ForSourceOnly: request.ForSourceOnly,
                ReplyParentMessageId: request.ReplyParentMessageId))
        };

        using var response = await http.SendAsync(message);
        response.EnsureSuccessStatusCode();

        var payload = await HelixJson.DeserializeAsync<HelixDataResponse<SendChatMessageApiResult>>(response) ?? new HelixDataResponse<SendChatMessageApiResult>([]);
        return MapToResponse(payload);
    }

    public async Task<GetChattersPageResponse> GetChattersAsync(string clientId, string? accessToken, string broadcasterId, string moderatorId, string? after)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, accessToken);
        var url = HelixQuery.Build("chat/chatters", new (string Key, string? Value)[]
        {
            ("broadcaster_id", broadcasterId),
            ("moderator_id", moderatorId),
            ("after", after)
        });

        using var response = await http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var payload = await HelixJson.DeserializeAsync<HelixPaginatedDataResponse<GetChattersApiItem>>(response) ?? new HelixPaginatedDataResponse<GetChattersApiItem>([], null);

        return MapToChattersPageResponse(payload);
    }

    public async Task SendShoutoutAsync(string clientId, string? accessToken, string fromBroadcasterId, string toBroadcasterId, string moderatorId)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, accessToken);
        var url = HelixQuery.Build("chat/shoutouts", new (string Key, string? Value)[]
        {
            ("from_broadcaster_id", fromBroadcasterId),
            ("to_broadcaster_id", toBroadcasterId),
            ("moderator_id", moderatorId)
        });

        using var response = await http.PostAsync(url, null);
        response.EnsureSuccessStatusCode();
    }

    public async Task SendChatAnnouncementAsync(string clientId, string? accessToken, string broadcasterId, string moderatorId, string message)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, accessToken);
        var url = HelixQuery.Build("chat/announcements", new (string Key, string? Value)[]
        {
            ("broadcaster_id", broadcasterId),
            ("moderator_id", moderatorId)
        });

        using var response = await http.PostAsync(
            url,
            HelixJson.CreateJsonContent(new SendChatAnnouncementRequestBody(Message: message)));
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<ChatBadgeSet>> GetGlobalChatBadgesAsync(string clientId, string? accessToken)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, accessToken);
        using var response = await http.GetAsync("chat/badges/global");
        response.EnsureSuccessStatusCode();
        var payload = await HelixJson.DeserializeAsync<HelixDataResponse<ChatBadgeSetApiItem>>(response) ?? new HelixDataResponse<ChatBadgeSetApiItem>([]);
        return MapToBadgeSets(payload.Data);
    }

    public async Task<IReadOnlyList<ChatBadgeSet>> GetChannelChatBadgesAsync(string clientId, string? accessToken, string broadcasterId)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, accessToken);
        using var response = await http.GetAsync(HelixQuery.Build("chat/badges", new (string Key, string? Value)[]
        {
            ("broadcaster_id", broadcasterId)
        }));
        response.EnsureSuccessStatusCode();
        var payload = await HelixJson.DeserializeAsync<HelixDataResponse<ChatBadgeSetApiItem>>(response) ?? new HelixDataResponse<ChatBadgeSetApiItem>([]);
        return MapToBadgeSets(payload.Data);
    }

    public async Task<IReadOnlyList<ChatEmoteSetItem>> GetGlobalEmotesAsync(string clientId, string? accessToken)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, accessToken);
        using var response = await http.GetAsync("chat/emotes/global");
        response.EnsureSuccessStatusCode();
        var payload = await HelixJson.DeserializeAsync<HelixDataResponse<ChatEmoteApiItem>>(response) ?? new HelixDataResponse<ChatEmoteApiItem>([]);
        return MapToEmoteItems(payload.Data);
    }

    public async Task<IReadOnlyList<ChatEmoteSetItem>> GetChannelEmotesAsync(string clientId, string? accessToken, string broadcasterId)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, accessToken);
        using var response = await http.GetAsync(HelixQuery.Build("chat/emotes", new (string Key, string? Value)[]
        {
            ("broadcaster_id", broadcasterId)
        }));
        response.EnsureSuccessStatusCode();
        var payload = await HelixJson.DeserializeAsync<HelixDataResponse<ChatEmoteApiItem>>(response) ?? new HelixDataResponse<ChatEmoteApiItem>([]);
        return MapToEmoteItems(payload.Data);
    }

    public async Task<IReadOnlyList<ChatEmoteSetItem>> GetUserEmotesAsync(string clientId, string userAccessToken, string userId, string? broadcasterId = null)
    {
        using var http = HelixHttp.CreateClient(_httpClientFactory, clientId, userAccessToken);
        var results = new List<ChatEmoteSetItem>();
        string? cursor = null;

        for (var page = 0; page < 100; page++)
        {
            var queryParams = new List<(string Key, string? Value)>
            {
                ("user_id", userId)
            };
            if (!string.IsNullOrWhiteSpace(broadcasterId))
            {
                queryParams.Add(("broadcaster_id", broadcasterId));
            }
            if (!string.IsNullOrWhiteSpace(cursor))
            {
                queryParams.Add(("after", cursor));
            }

            HttpResponseMessage? response = null;
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                response = await http.GetAsync(HelixQuery.Build("chat/emotes/user", queryParams));
                if ((int)response.StatusCode is 429 or >= 500 && attempt < 3)
                {
                    response.Dispose();
                    await Task.Delay(attempt * 250);
                    continue;
                }
                break;
            }

            using var finalResponse = response!;
            finalResponse.EnsureSuccessStatusCode();

            var payload = await HelixJson.DeserializeAsync<HelixPagedDataResponse<UserEmoteApiItem>>(finalResponse);
            if (payload?.Data is { Count: > 0 })
            {
                foreach (var item in payload.Data)
                {
                    if (string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Name))
                    {
                        continue;
                    }

                    var url = $"https://static-cdn.jtvnw.net/emoticons/v2/{item.Id}/default/dark/1.0";
                    results.Add(new ChatEmoteSetItem(item.Id, item.Name, url, item.EmoteType));
                }
            }

            cursor = payload?.Pagination?.Cursor;
            if (string.IsNullOrWhiteSpace(cursor))
            {
                break;
            }
        }

        return results;
    }

    private static SendChatMessageResponse MapToResponse(HelixDataResponse<SendChatMessageApiResult> source)
    {
        var data = source.Data
            .Select(item => new SendChatMessageResult(
                MessageId: item.MessageId,
                IsSent: item.IsSent,
                DropReason: item.DropReason == null
                    ? null
                    : new SendChatMessageDropReason(item.DropReason.Code, item.DropReason.Message)))
            .ToList();

        return new SendChatMessageResponse(data);
    }

    private static GetChattersPageResponse MapToChattersPageResponse(HelixPaginatedDataResponse<GetChattersApiItem> source)
    {
        var chatters = source.Data
            .Select(item => new Chatter(item.UserId, item.UserLogin))
            .ToList();

        return new GetChattersPageResponse(
            Data: chatters,
            Cursor: source.Pagination?.Cursor);
    }

    private static IReadOnlyList<ChatBadgeSet> MapToBadgeSets(IReadOnlyList<ChatBadgeSetApiItem> source)
    {
        if (source.Count == 0)
        {
            return [];
        }

        return source.Select(MapToBadgeSet).ToList();
    }

    private static ChatBadgeSet MapToBadgeSet(ChatBadgeSetApiItem source)
    {
        var versions = source.Versions
            .Select(v => new ChatBadgeVersion(
                Id: v.Id,
                ImageUrl1x: v.ImageUrl1x))
            .ToList();

        return new ChatBadgeSet(
            SetId: source.SetId,
            Versions: versions);
    }

    private static IReadOnlyList<ChatEmoteSetItem> MapToEmoteItems(IReadOnlyList<ChatEmoteApiItem> source)
    {
        if (source.Count == 0)
        {
            return [];
        }

        return source
            .Where(item => !string.IsNullOrEmpty(item.Images.Url1x))
            .Select(item => new ChatEmoteSetItem(item.Id, item.Name, item.Images.Url1x, item.EmoteType))
            .ToList();
    }

    private sealed record SendChatMessageRequestBody(
        [property: JsonPropertyName("broadcaster_id")] string BroadcasterId,
        [property: JsonPropertyName("sender_id")] string SenderId,
        [property: JsonPropertyName("message")] string Message,
        [property: JsonPropertyName("for_source_only")] bool? ForSourceOnly,
        [property: JsonPropertyName("reply_parent_message_id")] string? ReplyParentMessageId);

    private sealed record SendChatAnnouncementRequestBody(
        [property: JsonPropertyName("message")] string Message);

    private sealed record SendChatMessageApiResult(
        [property: JsonPropertyName("message_id")] string MessageId,
        [property: JsonPropertyName("is_sent")] bool IsSent,
        [property: JsonPropertyName("drop_reason")] SendChatMessageApiDropReason? DropReason);

    private sealed record SendChatMessageApiDropReason(
        [property: JsonPropertyName("code")] string? Code,
        [property: JsonPropertyName("message")] string? Message);

    private sealed record GetChattersApiItem(
        [property: JsonPropertyName("user_id")] string UserId,
        [property: JsonPropertyName("user_login")] string UserLogin);

    private sealed record ChatBadgeSetApiItem(
        [property: JsonPropertyName("set_id")] string SetId,
        [property: JsonPropertyName("versions")] IReadOnlyList<ChatBadgeVersionApiItem> Versions);

    private sealed record ChatBadgeVersionApiItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("image_url_1x")] string ImageUrl1x);

    private sealed record ChatEmoteApiItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("images")] ChatEmoteImagesApiItem Images,
        [property: JsonPropertyName("emote_type")] string? EmoteType = null);

    private sealed record UserEmoteApiItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("emote_type")] string? EmoteType = null);

    private sealed record HelixPagedDataResponse<T>(
        [property: JsonPropertyName("data")] IReadOnlyList<T> Data,
        [property: JsonPropertyName("pagination")] HelixPaginationCursor? Pagination = null);

    private sealed record HelixPaginationCursor(
        [property: JsonPropertyName("cursor")] string? Cursor);

    private sealed record ChatEmoteImagesApiItem(
        [property: JsonPropertyName("url_1x")] string Url1x);

}
