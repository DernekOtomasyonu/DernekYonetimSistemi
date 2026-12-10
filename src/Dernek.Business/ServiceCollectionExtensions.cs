using Dernek.Business.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;

namespace Dernek.Business;

public static class ServiceCollectionExtensions
{
    /// <summary>Tum is katmani servisleri. Web host tek satirla kaydeder.</summary>
    public static IServiceCollection AddDernekBusiness(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUserContext, CurrentUserContext>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IOrganizationProfileService, OrganizationProfileService>();
        services.AddScoped<ITeamService, TeamService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IAutomationService, AutomationService>();
        services.AddScoped<IMemberService, MemberService>();
        services.AddScoped<IFinanceService, FinanceService>();
        services.AddScoped<IAidService, AidService>();
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<IDigitalEnterpriseService, DigitalEnterpriseService>();
        services.AddScoped<IMemberPortalService, MemberPortalService>();
        // Dahili core-metot paylasimi icin somut FinanceService (Project/Aid servisleri kullanir)
        services.AddScoped<FinanceService>();
        services.AddScoped<ComplianceService>();
        services.AddScoped<AccountingService>();
        services.AddScoped<PrivacyOperationsService>();
        services.AddScoped<RegulatoryFormService>();
        services.AddScoped<AccessManagementService>();
        services.AddDataProtection();
        services.AddScoped<TelegramService>();
        return services;
    }
}
