namespace CommunicationManager.ViewModels;

public sealed record MqttReceivedSample(string Topic, string Payload)
{
    public string Display
    {
        get
        {
            var preview = Payload.Replace('\r', ' ').Replace('\n', ' ');
            if (preview.Length > 120) preview = preview[..120] + "...";
            return $"{Topic}: {preview}";
        }
    }
}
