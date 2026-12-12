using System.Diagnostics.CodeAnalysis;
using Blazing.Mvvm.ComponentModel;
using Blazing.Mvvm.Security.Wasm.Models.Auth;
using Blazing.Mvvm.Security.Wasm.Providers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.AspNetCore.Components;

namespace Blazing.Mvvm.Security.Wasm.ViewModels.Auth;

/// <summary>
/// ViewModel for handling user login, authentication, and navigation.
/// </summary>
[ViewModelDefinition(Lifetime = ServiceLifetime.Transient)]
public sealed partial class LoginViewModel(
    LocalAuthStateProvider authProvider,
    NavigationManager navigation)
    : ViewModelBase
{

    /// <summary>
    /// Gets or sets the login request containing user credentials.
    /// </summary>
    [ObservableProperty]
    private LoginRequest _loginRequest = new();


    /// <summary>
    /// Gets or sets the error message to display on login failure.
    /// </summary>
    [ObservableProperty]
    private string _errorMessage = string.Empty;


    /// <summary>
    /// Gets or sets a value indicating whether a login operation is in progress.
    /// </summary>
    [ObservableProperty]
    private bool _isLoggingIn;


    /// <summary>
    /// Gets or sets the return URL by the MvvmComponentBase from the page property.
    /// </summary>
    [ViewParameter]
    public string? ReturnUrl { get; set; }

    /// <summary>
    /// Attempts to log in the user using the provided credentials.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [RelayCommand]
    [SuppressMessage("Usage", "BL0013:Subscribe to AuthenticationStateChanged", Justification = "The login reads the new authentication state once, to decide where to navigate.")]
    private async Task SubmitAsync()
    {
        IsLoggingIn = true;
        ErrorMessage = string.Empty;

        try
        {
            await authProvider.LoginAsync(LoginRequest);

            var authState = await authProvider.GetAuthenticationStateAsync();

            if (authState.User.Identity?.IsAuthenticated == true)
            {
                navigation.NavigateTo(GetReturnPage());
            }
            else
            {
                ErrorMessage = "Invalid username or password.";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Login failed: {ex.Message}";
        }
        finally
        {
            IsLoggingIn = false;
        }
    }

    /// <summary>
    /// Gets the page to open after a successful login: <see cref="ReturnUrl"/>, or the secure page when there is no usable
    /// return URL. The login and sign-out pages are not usable, because they would show the login page again or sign the
    /// user out.
    /// </summary>
    /// <returns>The base-relative URL of the page.</returns>
    private string GetReturnPage()
    {
        if (string.IsNullOrEmpty(ReturnUrl))
        {
            return "secure";
        }

        var path = ReturnUrl.Split('?', '#')[0].Trim('/');
        return path.Equals("login", StringComparison.OrdinalIgnoreCase) || path.Equals("signout", StringComparison.OrdinalIgnoreCase)
            ? "secure"
            : ReturnUrl;
    }

    /// <summary>
    /// Clears the login form and error message.
    /// </summary>
    [RelayCommand]
    private void ClearForm()
    {
        LoginRequest = new LoginRequest();
        ErrorMessage = string.Empty;
    }
}
