using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
namespace JapaneseAI.DAL.Repositories;
public sealed class AccountRepository(UserManager<ApplicationUser> users):IAccountRepository
{
    public Task<ApplicationUser?> ByEmailAsync(string email)=>users.FindByEmailAsync(email);
    public Task<ApplicationUser?> ByIdAsync(Guid id)=>users.FindByIdAsync(id.ToString());
    public async Task<bool> CreateAsync(ApplicationUser user,string password)
    {
        try{
            var created=await users.CreateAsync(user,password);if(!created.Succeeded)return false;
            if((await users.AddToRoleAsync(user,"User")).Succeeded)return true;
            await users.DeleteAsync(user);return false;
        }catch(DbUpdateException e)when(e.InnerException is PostgresException{SqlState:"23505"}){return false;}
    }
    public async Task<bool> CheckPasswordAsync(ApplicationUser user,string password)
    {
        if(!user.EmailConfirmed||user.TwoFactorEnabled||await users.IsLockedOutAsync(user))return false;
        if(await users.CheckPasswordAsync(user,password)){await users.ResetAccessFailedCountAsync(user);return true;}
        if(user.LockoutEnabled)await users.AccessFailedAsync(user);return false;
    }
    public Task<IList<string>> RolesAsync(ApplicationUser user)=>users.GetRolesAsync(user);
    public Task<string> ConfirmationTokenAsync(ApplicationUser user)=>users.GenerateEmailConfirmationTokenAsync(user);
    public async Task<bool> ConfirmAsync(ApplicationUser user,string token)=>(await users.ConfirmEmailAsync(user,token)).Succeeded;
    public Task<string> ResetTokenAsync(ApplicationUser user)=>users.GeneratePasswordResetTokenAsync(user);
    public async Task<bool> ResetPasswordAsync(ApplicationUser user,string token,string password){
        if(!(await users.ResetPasswordAsync(user,token,password)).Succeeded)return false;
        await users.SetLockoutEndDateAsync(user,null);await users.ResetAccessFailedCountAsync(user);return true;
    }
}
