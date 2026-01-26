using Chat.Api.Api.User;
using Chat.Api.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Chat.Tests.Api.Controllers;

public sealed class UserControllerTests
{
    [Fact]
    public async Task Get_returns_unauthorized_when_user_is_null()
    {
        var um = CreateUserManager();
        um.Setup(x => x.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
            .ReturnsAsync((ApplicationUser?)null);

        var c = new UserController(um.Object);
        var result = await c.Get(CancellationToken.None);

        result.Result.Should().BeOfType<UnauthorizedResult>();
    }

    [Fact]
    public async Task Get_returns_current_user_when_authenticated()
    {
        var um = CreateUserManager();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "bruno", Email = "b@example.com" };
        um.Setup(x => x.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
            .ReturnsAsync(user);

        var c = new UserController(um.Object);
        var result = await c.Get(CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<CurrentUserResponse>().Subject;
        dto.UserId.Should().Be(user.Id);
        dto.UserName.Should().Be("bruno");
        dto.Email.Should().Be("b@example.com");
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        var options = Options.Create(new IdentityOptions());
        var pwdHasher = new PasswordHasher<ApplicationUser>();
        var userValidators = new List<IUserValidator<ApplicationUser>>();
        var pwdValidators = new List<IPasswordValidator<ApplicationUser>>();
        var normalizer = new UpperInvariantLookupNormalizer();
        var describer = new IdentityErrorDescriber();

        return new Mock<UserManager<ApplicationUser>>(
            store.Object,
            options,
            pwdHasher,
            userValidators,
            pwdValidators,
            normalizer,
            describer,
            null!,
            new NullLogger<UserManager<ApplicationUser>>());
    }
}


