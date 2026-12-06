using System.Net;
using System.Net.Http.Json;

namespace SecondChapter.Admin.Services;

/// <summary>
/// Calls the API's admin endpoints over the internal Docker network (port 8081, never exposed by the
/// proxy) with the shared internal key and the acting staff member (see StaffHeadersHandler).
/// </summary>
public sealed class AdminApiClient(HttpClient http, ILogger<AdminApiClient> logger)
{
    public async Task<ApiPing?> PingAsync(CancellationToken ct = default)
    {
        try
        {
            return await http.GetFromJsonAsync<ApiPing>("admin/v1/ping", ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Admin API ping failed");
            return null;
        }
    }

    public Task<ApiResult<PagedList<WaitlistItem>>> GetWaitlistAsync(int page, int pageSize, CancellationToken ct = default) =>
        GetJsonAsync<PagedList<WaitlistItem>>($"admin/v1/waitlist?page={page}&pageSize={pageSize}", ct);

    /// <summary>Staging only: the fake OTP sender's last code for a phone. Null if none or not available.</summary>
    public async Task<TestOtp?> GetTestOtpAsync(string phone, CancellationToken ct = default)
    {
        var result = await GetJsonAsync<TestOtp>($"admin/v1/test-otp?phone={Uri.EscapeDataString(phone)}", ct);
        return result.Value;
    }

    public Task<ApiResult<PagedList<QueueItem>>> GetVerificationQueueAsync(string view, int page, CancellationToken ct = default) =>
        GetJsonAsync<PagedList<QueueItem>>($"admin/v1/verifications?view={Uri.EscapeDataString(view)}&page={page}&pageSize=50", ct);

    public Task<ApiResult<CaseDetail>> GetVerificationAsync(Guid id, CancellationToken ct = default) =>
        GetJsonAsync<CaseDetail>($"admin/v1/verifications/{id}", ct);

    public Task<ApiResult<List<OcrHint>>> GetOcrHintsAsync(Guid id, Guid documentId, CancellationToken ct = default) =>
        GetJsonAsync<List<OcrHint>>($"admin/v1/verifications/{id}/documents/{documentId}/ocr", ct);

    /// <summary>claim, approve, reject, request-info or revoke. Returns null on success, else the API's error code.</summary>
    public async Task<string?> DecideAsync(Guid id, string action, string? reason = null, string? message = null, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.PostAsJsonAsync($"admin/v1/verifications/{id}/{action}", new { reason, message }, ct);
            if (response.IsSuccessStatusCode)
            {
                return null;
            }

            var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
            return problem.TryGetProperty("code", out var code) ? code.GetString() : $"http_{(int)response.StatusCode}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Verification decision call failed");
            return "unavailable";
        }
    }

    /// <summary>Decrypted document from the API for the reviewer who has the case; the caller disposes it.</summary>
    public Task<HttpResponseMessage> GetDocumentAsync(Guid id, Guid documentId, CancellationToken ct = default) =>
        http.GetAsync($"admin/v1/verifications/{id}/documents/{documentId}", HttpCompletionOption.ResponseHeadersRead, ct);

    public Task<ApiResult<PagedList<PhotoQueueItem>>> GetPhotoQueueAsync(CancellationToken ct = default) =>
        GetJsonAsync<PagedList<PhotoQueueItem>>("admin/v1/moderation/photos", ct);

    public Task<ApiResult<List<TextQueueItem>>> GetTextQueueAsync(CancellationToken ct = default) =>
        GetJsonAsync<List<TextQueueItem>>("admin/v1/moderation/texts", ct);

    public Task<HttpResponseMessage> GetModerationPhotoAsync(Guid id, CancellationToken ct = default) =>
        http.GetAsync($"admin/v1/moderation/photos/{id}/image", HttpCompletionOption.ResponseHeadersRead, ct);

    /// <summary>Null on success, else the API's error code.</summary>
    public Task<string?> ModeratePhotoAsync(Guid id, bool approve, string? reason, CancellationToken ct = default) =>
        PostAsync($"admin/v1/moderation/photos/{id}/decide", new { approve, reason }, ct);

    public Task<string?> ModerateTextAsync(Guid memberId, bool approve, string? reason, CancellationToken ct = default) =>
        PostAsync($"admin/v1/moderation/texts/{memberId}/decide", new { approve, reason }, ct);

    internal async Task<string?> PostAsync(string url, object body, CancellationToken ct)
    {
        try
        {
            using var response = await http.PostAsJsonAsync(url, body, ct);
            if (response.IsSuccessStatusCode)
            {
                return null;
            }

            var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
            return problem.TryGetProperty("code", out var code) ? code.GetString() : $"http_{(int)response.StatusCode}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Admin API call failed");
            return "unavailable";
        }
    }

    public Task<ApiResult<PagedList<PaymentItem>>> GetPaymentsAsync(Guid? memberId, int page, CancellationToken ct = default) =>
        GetJsonAsync<PagedList<PaymentItem>>($"admin/v1/billing/payments?page={page}{(memberId is { } m ? $"&memberId={m}" : "")}", ct);

    public Task<ApiResult<List<GuaranteeItem>>> GetReplyGuaranteeAsync(CancellationToken ct = default) =>
        GetJsonAsync<List<GuaranteeItem>>("admin/v1/billing/reply-guarantee", ct);

    public Task<string?> RefundAsync(Guid paymentId, long? amountPaise, string reason, CancellationToken ct = default) =>
        PostAsync($"admin/v1/billing/payments/{paymentId}/refund", new { amountPaise, reason }, ct);

    public Task<string?> ExtendAsync(Guid subscriptionId, int days, string reason, CancellationToken ct = default) =>
        PostAsync($"admin/v1/billing/subscriptions/{subscriptionId}/extend", new { days, reason }, ct);

    // M9 operations: funnel, health reports, alert test, feedback.
    public Task<ApiResult<FunnelView>> GetFunnelAsync(int days, CancellationToken ct = default) =>
        GetJsonAsync<FunnelView>($"admin/v1/ops/funnel?days={days}", ct);

    public Task<ApiResult<PagedList<HealthReportItem>>> GetHealthReportsAsync(int page, CancellationToken ct = default) =>
        GetJsonAsync<PagedList<HealthReportItem>>($"admin/v1/ops/health-reports?page={page}", ct);

    public Task<string?> RunHealthReportAsync(CancellationToken ct = default) => PostAsync("admin/v1/ops/health-reports/run", new { }, ct);

    public Task<string?> SendTestAlertAsync(CancellationToken ct = default) => PostAsync("admin/v1/ops/test-alert", new { }, ct);

    public Task<ApiResult<PagedList<FeedbackItem>>> GetFeedbackAsync(int page, CancellationToken ct = default) =>
        GetJsonAsync<PagedList<FeedbackItem>>($"admin/v1/ops/feedback?page={page}", ct);

    public Task<ApiResult<List<ReportItem>>> GetReportsAsync(string status, CancellationToken ct = default) =>
        GetJsonAsync<List<ReportItem>>($"admin/v1/reports?status={status}", ct);

    public Task<string?> ResolveReportAsync(Guid id, string outcome, string? note, CancellationToken ct = default) =>
        PostAsync($"admin/v1/reports/{id}/resolve", new { outcome, note }, ct);

    public Task<ApiResult<List<TicketItem>>> GetTicketsAsync(string status, CancellationToken ct = default) =>
        GetJsonAsync<List<TicketItem>>($"admin/v1/support/tickets?status={status}", ct);

    public Task<ApiResult<TicketItem>> GetTicketAsync(Guid id, CancellationToken ct = default) =>
        GetJsonAsync<TicketItem>($"admin/v1/support/tickets/{id}", ct);

    public Task<string?> ReplyToTicketAsync(Guid id, string message, CancellationToken ct = default) =>
        PostAsync($"admin/v1/support/tickets/{id}/reply", new { message }, ct);

    public Task<string?> CloseTicketAsync(Guid id, CancellationToken ct = default) =>
        PostAsync($"admin/v1/support/tickets/{id}/close", new { }, ct);

    /// <summary>Streams the CSV straight through; the caller disposes the response.</summary>
    public Task<HttpResponseMessage> ExportWaitlistAsync(CancellationToken ct = default) =>
        http.GetAsync("admin/v1/waitlist/export", HttpCompletionOption.ResponseHeadersRead, ct);

    internal async Task<ApiResult<T>> GetJsonAsync<T>(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                return ApiResult<T>.Forbidden();
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return ApiResult<T>.Unavailable();
            }

            response.EnsureSuccessStatusCode();
            return ApiResult<T>.Ok((await response.Content.ReadFromJsonAsync<T>(ct))!);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Admin API call failed: {Url}", url.Split('?')[0]);
            return ApiResult<T>.Unavailable();
        }
    }
}

public sealed record ApiResult<T>(T? Value, bool IsForbidden, bool IsUnavailable)
{
    public static ApiResult<T> Ok(T value) => new(value, false, false);
    public static ApiResult<T> Forbidden() => new(default, true, false);
    public static ApiResult<T> Unavailable() => new(default, false, true);
}

public sealed record ApiPing(string Status, string Service, string Version, string Environment, DateTimeOffset ServerTime);

public sealed record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total)
{
    public int PageCount => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

public sealed record WaitlistItem(
    Guid Id, string Name, string Phone, string City, string Language, int ConsentVersion, string ConsentText, DateTimeOffset CreatedAt);

public sealed record TestOtp(string Code, string Channel);

public sealed record QueueItem(Guid Id, string MemberName, string Claim, string Status, string IdentityCheck,
    DateTimeOffset? SubmittedAt, bool ClaimedByMe, bool ClaimedByOther);

public sealed record CaseDetail(Guid Id, Guid MemberId, string MemberName, string? Gender, string? DateOfBirth, string Claim,
    string Status, string IdentityCheck, int IdentityAttempts, string RequiredDocument, bool ClaimedByMe, Guid? ReviewerId,
    string? ReasonCode, string? MessageToMember, string? AppealNote, DateTimeOffset? SubmittedAt, DateTimeOffset? DecidedAt,
    List<DocumentItem> Documents, List<string> RejectionReasons, List<string> RevocationReasons);

public sealed record DocumentItem(Guid Id, string Kind, string ContentType, long SizeBytes, DateTimeOffset UploadedAt,
    bool Available, DateTimeOffset? DeletionVerifiedAt);

public sealed record OcrHint(string Label, string Value);

public sealed record PhotoQueueItem(Guid Id, Guid MemberId, string MemberName, string Status, string? ReasonCode, string? AppealNote, DateTimeOffset CreatedAt);

public sealed record TextQueueItem(Guid MemberId, string MemberName, string Text, string? ReasonCode, string? AppealNote);

public sealed record ReportItem(Guid Id, Guid? ReporterId, Guid TargetMemberId, string TargetName, string Reason, string? Note, bool Automatic,
    string Status, string? Outcome, DateTimeOffset CreatedAt, DateTimeOffset DueAt, bool Overdue, string? FlaggedMessage);

public sealed record TicketMessageItem(bool FromStaff, string Body, DateTimeOffset At);

public sealed record TicketItem(Guid Id, string Number, string Category, string Status, DateTimeOffset CreatedAt, DateTimeOffset ResponseDueAt,
    int ResponseHours, bool Escalated, Guid? EscalatedTo, List<TicketMessageItem> Messages);

public sealed record PaymentItem(Guid Id, Guid? MemberId, string PlanCode, long AmountPaise, long RefundedPaise, string Status,
    string? GatewayPaymentId, DateTimeOffset CreatedAt, DateTimeOffset? PaidAt, Guid? SubscriptionId, string Store = "razorpay",
    string? StoreEnvironment = null);

public sealed record GuaranteeItem(Guid MemberId, string MemberName, Guid SubscriptionId, string PlanCode, DateTimeOffset StartedAt,
    int ContactsMade, int Replies, Guid? LastPaymentId, int SuggestedExtensionDays = 7);

public sealed record FunnelStep(string Event, int Count, int? PercentOfPrevious);

public sealed record FunnelView(DateOnly From, DateOnly To, List<FunnelStep> Steps);

public sealed record HealthReportItem(DateOnly Day, DateTimeOffset CreatedAt, System.Text.Json.JsonElement Report);

public sealed record FeedbackItem(Guid Id, int Rating, string? Text, string Context, Guid? MemberId, DateTimeOffset CreatedAt);
