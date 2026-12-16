using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Channels;

namespace NewSpace.Api;

/// <summary>SMTP settings, bound from the "Mail" configuration section (e.g. Mail__Host, Mail__Password).</summary>
public sealed class MailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    /// <summary>STARTTLS. System.Net.Mail does not support implicit TLS on port 465; use 587.</summary>
    public bool EnableSsl { get; set; } = true;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "info@newspacegroup.sa";
    public string FromName { get; set; } = "New Space Co.";
    /// <summary>Team mailbox that receives every new consultation request.</summary>
    public string NotifyTo { get; set; } = "info@newspacegroup.sa";
    public string[] NotifyCc { get; set; } = ["pmo@newspacegroup.sa"];
    public bool SendClientConfirmation { get; set; } = true;

    public bool Enabled => !string.IsNullOrWhiteSpace(Host);
}

public sealed record InquiryMail(Guid Id, InquiryRequest Inquiry, DateTime ReceivedAt);

/// <summary>
/// Sends inquiry emails off the request path, so a slow or failing mail server never
/// blocks or fails a consultation submission. The inquiry is already stored in the database.
/// </summary>
public sealed class InquiryMailer(MailOptions options, ILogger<InquiryMailer> logger) : BackgroundService
{
    private readonly Channel<InquiryMail> queue = Channel.CreateBounded<InquiryMail>(
        new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public void Enqueue(InquiryMail mail)
    {
        if (!options.Enabled) return;
        if (!queue.Writer.TryWrite(mail)) logger.LogWarning("Inquiry email queue is full; emails for inquiry {InquiryId} were not sent.", mail.Id);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            logger.LogWarning("Mail__Host is not configured; inquiry notification and confirmation emails are disabled.");
            return;
        }
        await foreach (var mail in queue.Reader.ReadAllAsync(stoppingToken))
        {
            await SendSafelyAsync(TeamNotification(mail), "team notification", mail.Id, stoppingToken);
            if (options.SendClientConfirmation)
                await SendSafelyAsync(ClientConfirmation(mail), "client confirmation", mail.Id, stoppingToken);
        }
    }

    private async Task SendSafelyAsync(MailMessage message, string kind, Guid id, CancellationToken ct)
    {
        using (message)
        {
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    using var client = new SmtpClient(options.Host, options.Port) { EnableSsl = options.EnableSsl, DeliveryMethod = SmtpDeliveryMethod.Network, Timeout = 30000 };
                    if (!string.IsNullOrEmpty(options.Username)) client.Credentials = new NetworkCredential(options.Username, options.Password);
                    await client.SendMailAsync(message, ct);
                    return;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception e) when (e is SmtpException or InvalidOperationException or IOException)
                {
                    if (attempt == 3) { logger.LogError("Inquiry {Kind} email for {InquiryId} failed after {Attempts} attempts ({ErrorType}).", kind, id, attempt, e.GetType().Name); return; }
                    await Task.Delay(TimeSpan.FromSeconds(10 * attempt), ct);
                }
            }
        }
    }

    private MailMessage NewMessage()
    {
        var message = new MailMessage
        {
            From = new MailAddress(options.FromAddress, options.FromName, Encoding.UTF8),
            SubjectEncoding = Encoding.UTF8, BodyEncoding = Encoding.UTF8, HeadersEncoding = Encoding.UTF8,
        };
        return message;
    }

    private MailMessage TeamNotification(InquiryMail mail)
    {
        var q = mail.Inquiry;
        var message = NewMessage();
        message.To.Add(options.NotifyTo);
        foreach (var cc in options.NotifyCc.Where(c => !string.IsNullOrWhiteSpace(c))) message.CC.Add(cc);
        message.ReplyToList.Add(new MailAddress(q.Email!, q.Name, Encoding.UTF8));
        message.Subject = $"New consultation request: {q.Name} – {ServiceName(q.Service, "en")}";
        var rows = new (string Label, string? Value)[]
        {
            ("Name", q.Name), ("Email", q.Email), ("Phone", q.Phone), ("Organization", q.Organization),
            ("Service", ServiceName(q.Service, "en")), ("Language", q.Locale == "ar" ? "Arabic" : "English"),
            ("Received", mail.ReceivedAt.ToString("yyyy-MM-dd HH:mm 'UTC'")), ("Reference", mail.Id.ToString()),
        };
        var html = new StringBuilder();
        html.Append("<div style=\"font-family:Arial,sans-serif;font-size:14px;color:#1a1a1a\"><h2 style=\"margin:0 0 16px\">New consultation request</h2><table cellpadding=\"6\" style=\"border-collapse:collapse\">");
        foreach (var (label, value) in rows)
            html.Append("<tr><td style=\"font-weight:bold;vertical-align:top;border-bottom:1px solid #eee\">").Append(label).Append("</td><td style=\"border-bottom:1px solid #eee\">").Append(Encode(value)).Append("</td></tr>");
        html.Append("</table><h3 style=\"margin:20px 0 8px\">Message</h3><div style=\"white-space:pre-wrap;");
        if (q.Locale == "ar") html.Append("direction:rtl;text-align:right;");
        html.Append("\">").Append(Encode(q.Message)).Append("</div><p style=\"color:#666;font-size:12px;margin-top:24px\">Reply to this email to answer the client directly. The request is also stored in the admin dashboard.</p></div>");
        message.IsBodyHtml = true;
        message.Body = html.ToString();
        return message;
    }

    private MailMessage ClientConfirmation(InquiryMail mail)
    {
        var q = mail.Inquiry;
        var message = NewMessage();
        message.To.Add(new MailAddress(q.Email!, q.Name, Encoding.UTF8));
        message.ReplyToList.Add(new MailAddress(options.NotifyTo, options.FromName, Encoding.UTF8));
        var name = Encode(q.Name);
        if (q.Locale == "ar")
        {
            message.Subject = "تم استلام طلبك – نيو سبيس";
            message.Body = "<div dir=\"rtl\" style=\"font-family:Tahoma,Arial,sans-serif;font-size:15px;line-height:1.7;color:#1a1a1a;text-align:right\">"
                + $"<p>مرحبًا {name}،</p>"
                + $"<p>شكرًا لتواصلك مع نيو سبيس. نؤكد استلام طلب الاستشارة الخاص بك بشأن <strong>{Encode(ServiceName(q.Service, "ar"))}</strong>.</p>"
                + "<p>سيتواصل معك فريقنا الاستشاري خلال يوم عمل واحد.</p>"
                + "<p>مع أطيب التحيات،<br>فريق نيو سبيس</p>"
                + "<p style=\"color:#777;font-size:12px\">هذه رسالة تلقائية لتأكيد الاستلام.</p></div>";
        }
        else
        {
            message.Subject = "We have received your request – New Space";
            message.Body = "<div style=\"font-family:Arial,sans-serif;font-size:15px;line-height:1.6;color:#1a1a1a\">"
                + $"<p>Dear {name},</p>"
                + $"<p>Thank you for contacting New Space. We confirm that we have received your consultation request regarding <strong>{Encode(ServiceName(q.Service, "en"))}</strong>.</p>"
                + "<p>Our advisory team will respond within one business day.</p>"
                + "<p>Kind regards,<br>The New Space team</p>"
                + "<p style=\"color:#777;font-size:12px\">This is an automated confirmation of receipt.</p></div>";
        }
        message.IsBodyHtml = true;
        return message;
    }

    private static string Encode(string? value) => string.IsNullOrEmpty(value) ? "—" : WebUtility.HtmlEncode(value);

    private static string ServiceName(string? id, string locale) => (id, locale) switch
    {
        ("custom-software", "ar") => "البرمجيات المخصصة",
        ("modernization", "ar") => "الأتمتة وتحديث الأنظمة",
        ("quality-engineering", "ar") => "هندسة الجودة",
        ("specialist-teams", "ar") => "الفرق المتخصصة",
        ("ai-data", "ar") => "استشارات الذكاء الاصطناعي والبيانات",
        ("not-sure", "ar") => "لم يُحدَّد بعد",
        ("custom-software", _) => "Custom software",
        ("modernization", _) => "Automation & modernization",
        ("quality-engineering", _) => "Quality engineering",
        ("specialist-teams", _) => "Specialist teams",
        ("ai-data", _) => "AI & data advisory",
        _ => "Not sure yet",
    };
}
