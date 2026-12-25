using System.Net;
using System.Net.Mail;

namespace UB.Web.Services.Email;

public interface IEmailService
{
    /// <summary>Address of the program owner that is told about new sign-ups and payment slips (Email:AdminEmail).</summary>
    string? AdminEmail { get; }

    /// <summary>
    /// Sends in the background. Never throws: a mail problem (no SMTP set up, server down) must not stop a sign-up or an approval;
    /// it is only written to the log.
    /// </summary>
    void Send(string? to, string subject, string htmlBody);
}

/// <summary>SMTP mail (System.Net.Mail). Settings: section "Email" in appsettings.json; with Enabled = false nothing is sent.</summary>
public sealed class SmtpEmailService : IEmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmtpEmailService> _log;

    public SmtpEmailService(IConfiguration config, ILogger<SmtpEmailService> log) { _config = config; _log = log; }

    public string? AdminEmail => _config["Email:AdminEmail"];

    public void Send(string? to, string subject, string htmlBody)
    {
        if (!_config.GetValue<bool>("Email:Enabled")) return;
        if (string.IsNullOrWhiteSpace(to)) { _log.LogWarning("Email not sent ({Subject}): no recipient", subject); return; }
        var host = _config["Email:Host"];
        var from = _config["Email:FromAddress"];
        if (string.IsNullOrWhiteSpace(from)) from = _config["Email:UserName"];   // Outlook / Gmail only send as the signed-in account
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from)) { _log.LogWarning("Email not sent ({Subject}): Email:Host and Email:FromAddress (or UserName) are not set", subject); return; }

        var port = _config.GetValue<int?>("Email:Port") ?? 587;
        var ssl = _config.GetValue<bool?>("Email:EnableSsl") ?? true;
        var user = _config["Email:UserName"];
        var pass = _config["Email:Password"];
        var fromName = _config["Email:FromName"] ?? "Sellflow";

        _ = Task.Run(() =>
        {
            try
            {
                using var msg = new MailMessage { From = new MailAddress(from, fromName), Subject = subject, Body = htmlBody, IsBodyHtml = true,
                    SubjectEncoding = System.Text.Encoding.UTF8, BodyEncoding = System.Text.Encoding.UTF8 };
                msg.To.Add(to);
                using var smtp = new SmtpClient(host, port) { EnableSsl = ssl, Timeout = 20000 };
                if (!string.IsNullOrWhiteSpace(user)) smtp.Credentials = new NetworkCredential(user, pass);
                smtp.Send(msg);
            }
            catch (Exception ex) { _log.LogError(ex, "Email to {To} failed ({Subject})", to, subject); }
        });
    }
}
