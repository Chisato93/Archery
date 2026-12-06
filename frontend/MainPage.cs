using System.Reflection;

namespace Archery.App;

public sealed class MainPage : ContentPage
{
    private static readonly HttpClient Api = new() { Timeout = TimeSpan.FromSeconds(5) };
    private readonly Button checkButton = new() { Text = "Check API connection" };
    private readonly Label status = new();

    public MainPage()
    {
        Title = "Archery";
        checkButton.Clicked += CheckApiConnection;
        Content = new VerticalStackLayout
        {
            Padding = new Thickness(24, 48),
            Spacing = 16,
            Children =
            {
                new Label { Text = "Archery", FontSize = 32 },
                checkButton,
                status
            }
        };
    }

    private async void CheckApiConnection(object? sender, EventArgs e)
    {
        string? address = typeof(MainPage).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "ArcheryApiUrl")?.Value;

        if (!Uri.TryCreate(address, UriKind.Absolute, out Uri? baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
        {
            status.Text = "Set ArcheryApiUrl to connect to the API.";
            return;
        }

        checkButton.IsEnabled = false;
        status.Text = "Connecting…";

        try
        {
            var healthUri = new Uri(new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/"), "api/health/");
            using var response = await Api.GetAsync(healthUri);
            status.Text = response.IsSuccessStatusCode
                ? "API connected."
                : $"API returned HTTP {(int)response.StatusCode}.";
        }
        catch (HttpRequestException)
        {
            status.Text = "Could not connect to the API.";
        }
        catch (OperationCanceledException)
        {
            status.Text = "The API connection timed out.";
        }
        finally
        {
            checkButton.IsEnabled = true;
        }
    }
}
