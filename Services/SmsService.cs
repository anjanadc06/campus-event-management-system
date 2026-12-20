namespace CampusEvents.Services;

public class SmsSettings
{
    public bool Enabled { get; set; } = true;
    public string Provider { get; set; } = "Simulated";
}

/// <summary>
/// SMS gateway. A real SMS provider (e.g. Twilio, Vonage) needs a paid account,
/// so for local deployment the message is SIMULATED: it is written to the
/// console log and stored in the Notifications table with Channel = "Sms".
/// To go live, replace the body of SendAsync with the provider's API call.
/// </summary>
public class SmsService
{
    private readonly SmsSettings _settings;
    private readonly ILogger<SmsService> _logger;

    public SmsService(Microsoft.Extensions.Options.IOptions<SmsSettings> settings, ILogger<SmsService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public Task<string> SendAsync(string phoneNumber, string text)
    {
        if (!_settings.Enabled) return Task.FromResult("Not sent (SMS disabled)");

        _logger.LogInformation("[SMS - {Provider}] To {Phone}: {Text}", _settings.Provider, phoneNumber, text);
        return Task.FromResult($"Simulated SMS to {phoneNumber}");
    }
}
