using Blazing.Mvvm.Components.Validation;
using Blazing.Mvvm.Tests.Components.Models;
using Microsoft.AspNetCore.Components.Forms;

namespace Blazing.Mvvm.Tests.UnitTests;

/// <summary>
/// Unit tests for <see cref="EditContextObservableValidatorHandler"/> covering validation, error handling, and disposal scenarios.
/// </summary>
public class EditContextObservableValidatorHandlerTests
{
    /// <summary>
    /// Tests that instantiating the handler with an invalid model throws <see cref="InvalidOperationException"/>.
    /// </summary>
    [Fact]
    public void GivenInstantiation_WhenCannotHandleEditContextModel_ShouldThrowInvalidOperationException()
    {
        // Arrange
        const string expectedMessage = "EditContextObservableValidatorHandler requires a model that inherits from ObservableValidator and has a protected method named 'ValidateAllProperties'.";
        var editContext = new EditContext(new object());
        editContext.GetValidationMessages();

        // Act
        var act = () => new EditContextObservableValidatorHandler(editContext);

        // Assert
        act.ShouldThrow<InvalidOperationException>().Message.ShouldBe(expectedMessage);
    }

    /// <summary>
    /// Tests that validation requests validate the model and update validation messages.
    /// </summary>
    [Fact]
    public async Task GivenInstantiated_WhenValidationsRequested_ShouldValidateModel()
    {
        // Arrange
        var contactInfo = new ContactInfo();
        var editContext = new EditContext(contactInfo);
        var sut = new EditContextObservableValidatorHandler(editContext);

        // Act
        await ValidateAsync(editContext);

        // Assert
        editContext.GetValidationMessages().ShouldNotBeEmpty();
        contactInfo.GetErrors().ShouldNotBeEmpty();
        editContext.GetValidationMessages().ShouldBe(
            contactInfo.GetErrors().Select(x => x.ErrorMessage),
            ignoreOrder: true);
    }

    /// <summary>
    /// Tests that invalid model property updates result in validation errors.
    /// </summary>
    [Fact]
    public void GivenModelPropertyHasNoErrors_WhenModelPropertyIsInvalid_ShouldUpdateValidationMessagesWithErrors()
    {
        // Arrange
        var contactInfo = new ContactInfo();
        var editContext = new EditContext(contactInfo);
        var sut = new EditContextObservableValidatorHandler(editContext);

        // Act
        contactInfo.Name = "1";

        // Assert
        editContext.GetValidationMessages().ShouldNotBeEmpty();
        contactInfo.GetErrors().ShouldNotBeEmpty();
        editContext.GetValidationMessages().ShouldBe(
            contactInfo.GetErrors().Select(x => x.ErrorMessage),
            ignoreOrder: true);
    }

    /// <summary>
    /// Tests that valid model property updates clear previous validation errors.
    /// </summary>
    [Fact]
    public void GivenModelPropertyHasErrors_WhenModelPropertyIsValid_ShouldClearPropertyErrors()
    {
        // Arrange
        var contactInfo = new ContactInfo();
        var editContext = new EditContext(contactInfo);
        var sut = new EditContextObservableValidatorHandler(editContext);
        contactInfo.Name = "1";

        // Act
        contactInfo.Name = "John Doe";

        // Assert
        editContext.GetValidationMessages().ShouldBeEmpty();
        contactInfo.GetErrors().ShouldBeEmpty();
    }

    /// <summary>
    /// Tests that disposing the handler unsubscribes from events and clears validation messages.
    /// </summary>
    [Fact]
    public async Task GivenHandler_WhenDisposed_ShouldUnsubscribeFromEventsAndClearValidationMessages()
    {
        var editContext = new EditContext(new ContactInfo());
        var sut = new EditContextObservableValidatorHandler(editContext);
        await ValidateAsync(editContext);

        // Act
        sut.Dispose();
        await ValidateAsync(editContext);

        // Assert
        editContext.GetValidationMessages().ShouldBeEmpty();
    }

#if NET11_0_OR_GREATER
    /// <summary>
    /// Tests that the asynchronous validation of ASP.NET Core 11 reaches the handler and reports the model's error messages.
    /// </summary>
    [Fact]
    public async Task GivenInstantiated_WhenValidatedAsync_ShouldReportModelErrorMessages()
    {
        // Arrange
        var editContext = new EditContext(new ContactInfo());
        using var sut = new EditContextObservableValidatorHandler(editContext);

        // Act
        await editContext.ValidateAsync(TestContext.Current.CancellationToken);

        // Assert
        editContext.GetValidationMessages().ShouldBe(
            ["The Name field is required.", "The Email field is required.", "The Phone Number field is required."],
            ignoreOrder: true);
    }
#endif

    // EditContext.Validate is obsolete from ASP.NET Core 11, and ValidateAsync does not exist before it
    private static Task ValidateAsync(EditContext editContext)
    {
#if NET11_0_OR_GREATER
        return editContext.ValidateAsync(TestContext.Current.CancellationToken);
#else
        editContext.Validate();
        return Task.CompletedTask;
#endif
    }
}
