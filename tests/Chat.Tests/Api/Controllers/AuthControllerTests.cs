using Chat.Api.Api.Auth;
using Chat.Api.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Chat.Tests.Api.Controllers;

public sealed class AuthControllerTests
{
    [Fact]
    public async Task Register_returns_validation_problem_when_missing_fields()
    {
        var (um, sm) = CreateManagers();
        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Register(new RegisterRequest("", "", ""), CancellationToken.None);

        var obj = result.Should().BeOfType<ObjectResult>().Subject;
        obj.Value.Should().BeAssignableTo<ValidationProblemDetails>();
        obj.Value.Should().NotBeNull();
    }

    [Fact]
    public async Task Register_returns_validation_problem_when_create_fails()
    {
        var (um, sm) = CreateManagers();
        um.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "bad" }));

        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Register(new RegisterRequest("u", "u@example.com", "Password123!"), CancellationToken.None);

        var obj = result.Should().BeOfType<ObjectResult>().Subject;
        obj.Value.Should().BeAssignableTo<ValidationProblemDetails>();
        obj.Value.Should().NotBeNull();
    }

    [Fact]
    public async Task Register_returns_no_content_and_signs_in_when_success()
    {
        var (um, sm) = CreateManagers();
        um.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);

        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Register(new RegisterRequest(" u ", " u@example.com ", "Password123!"), CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
        sm.Verify(x => x.SignInAsync(It.IsAny<ApplicationUser>(), true, null), Times.Once);
    }

    [Fact]
    public async Task Login_returns_validation_problem_when_missing_fields()
    {
        var (um, sm) = CreateManagers();
        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Login(new LoginRequest("", ""), CancellationToken.None);

        var obj = result.Should().BeOfType<ObjectResult>().Subject;
        obj.Value.Should().BeAssignableTo<ValidationProblemDetails>();
        obj.Value.Should().NotBeNull();
    }

    [Fact]
    public async Task Login_returns_unauthorized_when_user_not_found()
    {
        var (um, sm) = CreateManagers();
        um.Setup(x => x.FindByEmailAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);
        um.Setup(x => x.FindByNameAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);

        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Login(new LoginRequest("nobody", "pw"), CancellationToken.None);

        result.Should().BeOfType<UnauthorizedResult>();
    }

    [Fact]
    public async Task Login_returns_unauthorized_when_password_sign_in_fails()
    {
        var (um, sm) = CreateManagers();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "u", Email = "u@example.com" };
        um.Setup(x => x.FindByNameAsync("u")).ReturnsAsync(user);
        sm.Setup(x => x.PasswordSignInAsync(user, "pw", true, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Failed);

        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Login(new LoginRequest("u", "pw"), CancellationToken.None);

        result.Should().BeOfType<UnauthorizedResult>();
    }

    [Fact]
    public async Task Login_returns_no_content_when_success_username()
    {
        var (um, sm) = CreateManagers();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "u", Email = "u@example.com" };
        um.Setup(x => x.FindByNameAsync("u")).ReturnsAsync(user);
        sm.Setup(x => x.PasswordSignInAsync(user, "pw", true, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);

        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Login(new LoginRequest("u", "pw"), CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Login_returns_no_content_when_success_email()
    {
        var (um, sm) = CreateManagers();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "u", Email = "u@example.com" };
        um.Setup(x => x.FindByEmailAsync("u@example.com")).ReturnsAsync(user);
        sm.Setup(x => x.PasswordSignInAsync(user, "pw", true, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);

        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Login(new LoginRequest("u@example.com", "pw"), CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Logout_signs_out_and_returns_no_content()
    {
        var (um, sm) = CreateManagers();
        var c = new AuthController(um.Object, sm.Object);

        var result = await c.Logout(CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
        sm.Verify(x => x.SignOutAsync(), Times.Once);
    }

    private static (Mock<UserManager<ApplicationUser>> UserManager, Mock<SignInManager<ApplicationUser>> SignInManager) CreateManagers()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        var options = Options.Create(new IdentityOptions());
        var pwdHasher = new PasswordHasher<ApplicationUser>();
        var userValidators = new List<IUserValidator<ApplicationUser>>();
        var pwdValidators = new List<IPasswordValidator<ApplicationUser>>();
        var normalizer = new UpperInvariantLookupNormalizer();
        var describer = new IdentityErrorDescriber();

        var um = new Mock<UserManager<ApplicationUser>>(
            store.Object,
            options,
            pwdHasher,
            userValidators,
            pwdValidators,
            normalizer,
            describer,
            null!,
            new NullLogger<UserManager<ApplicationUser>>());

        var contextAccessor = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var schemes = new Mock<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>();
        var userConfirmation = new Mock<IUserConfirmation<ApplicationUser>>();

        var sm = new Mock<SignInManager<ApplicationUser>>(
            um.Object,
            contextAccessor.Object,
            claimsFactory.Object,
            options,
            new NullLogger<SignInManager<ApplicationUser>>(),
            schemes.Object,
            userConfirmation.Object);

        // Default behaviors
        um.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>())).ReturnsAsync(IdentityResult.Success);
        sm.Setup(x => x.SignInAsync(It.IsAny<ApplicationUser>(), true, null)).Returns(Task.CompletedTask);
        sm.Setup(x => x.SignOutAsync()).Returns(Task.CompletedTask);

        return (um, sm);
    }
}


