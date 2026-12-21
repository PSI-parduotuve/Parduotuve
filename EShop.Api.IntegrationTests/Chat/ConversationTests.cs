using System.Net;
using System.Text.Json;
using EShop.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EShop.Api.IntegrationTests.Chat;

public class ConversationTests(WebApplicationFactory<Program> factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task GetConversations_WhenConversationExists_ReturnsConversationInList()
    {
        var conversationId = await AuthClient.CreateOtherUserConversationAsync(Factory.Services);

        var listRes = await AuthClient.GetAsync("/api/chat/conversations");

        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await listRes.Content.ReadAsStreamAsync());
        Assert.Contains(doc.RootElement.EnumerateArray(), c => c.GetProperty("id").GetInt32() == conversationId);
    }

    [Fact]
    public async Task DeleteConversation_ExistingConversation_HidesItFromUserList()
    {
        var conversationId = await AuthClient.CreateOtherUserConversationAsync(Factory.Services);

        var delRes = await AuthClient.DeleteAsync($"/api/chat/conversations/{conversationId}");

        Assert.Equal(HttpStatusCode.OK, delRes.StatusCode);
        var listAfterRes = await AuthClient.GetAsync("/api/chat/conversations");
        using var docAfter = await JsonDocument.ParseAsync(await listAfterRes.Content.ReadAsStreamAsync());
        Assert.Empty(docAfter.RootElement.EnumerateArray());
    }

    [Fact]
    public async Task CreateConversation_AfterDeletionWithAnotherItem_RestoresAndReusesConversation()
    {
        var firstItemId = await Factory.Services.CreateTestItemForOwnerAsync(
            "other-user-999",
            "Pirmas daiktas");
        var secondItemId = await Factory.Services.CreateTestItemForOwnerAsync(
            "other-user-999",
            "Antras daiktas");

        var firstResponse = await AuthClient.PostAsync(
            $"/api/chat/conversations?itemId={firstItemId}",
            null);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        using var firstDoc = await JsonDocument.ParseAsync(await firstResponse.Content.ReadAsStreamAsync());
        var firstConversationId = firstDoc.RootElement.GetProperty("id").GetInt32();

        var deleteResponse = await AuthClient.DeleteAsync(
            $"/api/chat/conversations/{firstConversationId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var reopenedResponse = await AuthClient.PostAsync(
            $"/api/chat/conversations?itemId={secondItemId}",
            null);
        Assert.Equal(HttpStatusCode.OK, reopenedResponse.StatusCode);
        using var reopenedDoc = await JsonDocument.ParseAsync(await reopenedResponse.Content.ReadAsStreamAsync());
        Assert.Equal(firstConversationId, reopenedDoc.RootElement.GetProperty("id").GetInt32());

        var listResponse = await AuthClient.GetAsync("/api/chat/conversations");
        using var listDoc = await JsonDocument.ParseAsync(await listResponse.Content.ReadAsStreamAsync());
        var conversation = Assert.Single(listDoc.RootElement.EnumerateArray());
        Assert.Equal(secondItemId, conversation.GetProperty("itemId").GetInt32());
    }
}