using Microsoft.Web.WebView2.Core;
using Nexum.Helpers;
using Nexum.Models;
using Windows.Graphics;
using Xunit;

namespace Nexum.Tests;

/// <summary>
/// Pruebas de la capa de navegación añadida para que las páginas que fallan de forma intermitente
/// tengan un comportamiento predecible: clasificación del error, política de reintento y origen.
/// </summary>
public sealed class NavigationErrorTests
{
    [Theory]
    [InlineData(CoreWebView2WebErrorStatus.Timeout, NavigationErrorClass.Transient)]
    [InlineData(CoreWebView2WebErrorStatus.ConnectionReset, NavigationErrorClass.Transient)]
    [InlineData(CoreWebView2WebErrorStatus.HostNameNotResolved, NavigationErrorClass.Transient)]
    [InlineData(CoreWebView2WebErrorStatus.CertificateExpired, NavigationErrorClass.Certificate)]
    [InlineData(CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect, NavigationErrorClass.Certificate)]
    [InlineData(CoreWebView2WebErrorStatus.ValidProxyAuthenticationRequired, NavigationErrorClass.Authentication)]
    [InlineData(CoreWebView2WebErrorStatus.OperationCanceled, NavigationErrorClass.Permanent)]
    public void Classify_MapsEngineStatusToAnActionableClass(
        CoreWebView2WebErrorStatus status,
        NavigationErrorClass expected)
    {
        Assert.Equal(expected, NavigationErrorClassifier.Classify(status));
    }

    [Fact]
    public void IsRetryable_OnlyAcceptsTransientFailures()
    {
        Assert.True(NavigationErrorClassifier.IsRetryable(CoreWebView2WebErrorStatus.Timeout));
        Assert.False(NavigationErrorClassifier.IsRetryable(CoreWebView2WebErrorStatus.CertificateExpired));
        Assert.False(NavigationErrorClassifier.IsRetryable(CoreWebView2WebErrorStatus.ValidProxyAuthenticationRequired));
        Assert.False(NavigationErrorClassifier.IsRetryable(CoreWebView2WebErrorStatus.OperationCanceled));
    }

    [Fact]
    public void MessageKey_ExplainsEachClass()
    {
        Assert.Equal("ErrorTransientMessage", NavigationErrorClassifier.MessageKey(CoreWebView2WebErrorStatus.Timeout));
        Assert.Equal("ErrorCertificateMessage", NavigationErrorClassifier.MessageKey(CoreWebView2WebErrorStatus.CertificateIsInvalid));
        Assert.Equal("ErrorAuthMessage", NavigationErrorClassifier.MessageKey(CoreWebView2WebErrorStatus.ValidAuthenticationCredentialsRequired));
    }

    [Fact]
    public void RetryPolicy_DoesNotRetryCertificateErrors()
    {
        // Aceptar un certificado es una decisión del usuario: reintentar en bucle la escondería.
        var action = NavigationRetryPolicy.Decide(
            CoreWebView2WebErrorStatus.CertificateExpired,
            attemptsMade: 1,
            schemeWasGuessed: true);

        Assert.Equal(NavigationRetryAction.None, action);
    }

    [Fact]
    public void RetryPolicy_TriesHttpOnceWhenTheSchemeWasGuessed()
    {
        var action = NavigationRetryPolicy.Decide(
            CoreWebView2WebErrorStatus.CannotConnect,
            attemptsMade: 1,
            schemeWasGuessed: true);

        Assert.Equal(NavigationRetryAction.RetryHttp, action);
    }

    [Fact]
    public void RetryPolicy_RepeatsTheSameAddressWhenTheSchemeWasTyped()
    {
        var action = NavigationRetryPolicy.Decide(
            CoreWebView2WebErrorStatus.Timeout,
            attemptsMade: 1,
            schemeWasGuessed: false);

        Assert.Equal(NavigationRetryAction.RetrySame, action);
    }

    [Fact]
    public void RetryPolicy_StopsAtTheAttemptLimit()
    {
        var action = NavigationRetryPolicy.Decide(
            CoreWebView2WebErrorStatus.Timeout,
            attemptsMade: NavigationRetryPolicy.MaxAttempts,
            schemeWasGuessed: false);

        Assert.Equal(NavigationRetryAction.None, action);
        Assert.True(NavigationRetryPolicy.DelayMilliseconds(1) < NavigationRetryPolicy.DelayMilliseconds(2));
    }
}

public sealed class OriginsTests
{
    [Theory]
    [InlineData("https://ia.montecristo.red/chat?x=1", "https://ia.montecristo.red")]
    [InlineData("http://intranet.local:8080/panel", "http://intranet.local:8080")]
    [InlineData("https://web.whatsapp.com", "https://web.whatsapp.com")]
    public void FromUri_KeepsOnlySchemeHostAndNonDefaultPort(string input, string expected)
    {
        Assert.Equal(expected, Origins.FromUri(input));
    }

    [Fact]
    public void FromUri_ReturnsTheInputWhenItIsNotAnAbsoluteUri()
    {
        Assert.Equal("texto", Origins.FromUri("texto"));
        Assert.Equal(string.Empty, Origins.FromUri(null));
    }

    [Fact]
    public void ToHttp_OnlyConvertsHttpsAddresses()
    {
        Assert.Equal("http://ia.montecristo.red/chat", Origins.ToHttp("https://ia.montecristo.red/chat"));
        Assert.Null(Origins.ToHttp("http://ia.montecristo.red/chat"));
        Assert.Null(Origins.ToHttp("no-es-una-url"));
    }
}

