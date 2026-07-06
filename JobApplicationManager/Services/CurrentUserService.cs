using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace JobApplicationManager.Services
{
    public interface ICurrentUserService
    {
        /// <summary>Returns the signed-in user's id, or null when anonymous.</summary>
        Task<string?> GetUserIdAsync();

        /// <summary>Returns the signed-in user's id or throws when anonymous.</summary>
        Task<string> RequireUserIdAsync();
    }

    public class CurrentUserService : ICurrentUserService
    {
        private readonly AuthenticationStateProvider _authStateProvider;

        public CurrentUserService(AuthenticationStateProvider authStateProvider)
        {
            _authStateProvider = authStateProvider;
        }

        public async Task<string?> GetUserIdAsync()
        {
            var state = await _authStateProvider.GetAuthenticationStateAsync();
            return state.User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        public async Task<string> RequireUserIdAsync()
        {
            return await GetUserIdAsync()
                ?? throw new InvalidOperationException("No signed-in user.");
        }
    }
}
