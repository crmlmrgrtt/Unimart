using System.Net;
using System.Net.Mail;

namespace Unimart.Services;

public class EmailService : IEmailService
{
    private readonly IConfiguration _config;

    public EmailService(IConfiguration config)
    {
        _config = config;
    }

    public async Task SendOtpEmailAsync(string toEmail, string fullName, string otpCode)
    {
        var host = _config["EmailSettings:SmtpHost"]!;
        var port = int.Parse(_config["EmailSettings:SmtpPort"]!);
        var senderName = _config["EmailSettings:SenderName"]!;
        var senderEmail = _config["EmailSettings:SenderEmail"]!;
        var appPassword = _config["EmailSettings:AppPassword"]!;

        using var client = new SmtpClient(host, port)
        {
            Credentials = new NetworkCredential(senderEmail, appPassword),
            EnableSsl = true
        };

        var mail = new MailMessage
        {
            From = new MailAddress(senderEmail, senderName),
            Subject = "Unimart DWCC - Account Verification OTP",
            Body = $"""
                Hello {fullName},

                Your One-Time Password (OTP) for Unimart DWCC registration is:

                {otpCode}

                This code expires in 10 minutes. If you did not request this, please ignore this email.
                """,
            IsBodyHtml = false
        };
        mail.To.Add(toEmail);

        await client.SendMailAsync(mail);
    }
}