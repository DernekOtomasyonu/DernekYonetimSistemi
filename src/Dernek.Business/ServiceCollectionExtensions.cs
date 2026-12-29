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
        services.AddScoped<AddressDirectoryService>();
        services.AddScoped<BankDirectoryService>();
        services.AddScoped<DonationFormService>();
        services.AddScoped<IOrganizationProfileService, OrganizationProfileService>();
        services.AddScoped<DocumentPrintService>();
        services.AddScoped<ITeamService, TeamService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IAutomationService, AutomationService>();
        services.AddScoped<IMemberService, MemberService>();
        services.AddScoped<DonorRelationshipService>();
        services.AddScoped<DonorInvitationDelivery>();
        services.AddScoped<IFinanceService, FinanceService>();
        services.AddScoped<IAidService, AidService>();
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<IDigitalEnterpriseService, DigitalEnterpriseService>();
        services.AddScoped<IMemberPortalService, MemberPortalService>();
        services.AddScoped<MemberImageService>();
        // Dahili core-metot paylasimi icin somut FinanceService (Project/Aid servisleri kullanir)
        services.AddScoped<FinanceService>();
        services.AddScoped<CampaignOperationService>();
        services.AddScoped<CampaignCatalogService>();
        services.AddScoped<CampaignEvidenceReviewService>();
        services.AddScoped<CampaignAnimalService>();
        services.AddScoped<CampaignAllocationService>();
        services.AddScoped<QurbaniFieldService>();
        services.AddScoped<OperationLabelService>();
        services.AddScoped<FieldStaffService>();
        services.AddScoped<FieldTaskService>();
        services.AddScoped<FieldMediaService>();
        services.AddScoped<DonorActivityService>();
        services.AddScoped<WaterProjectService>();
        services.AddScoped<OperationReportService>();
        services.AddScoped<CampaignOrderService>();
        services.AddScoped<ProxyAuthorizationService>();
        services.AddScoped<ShareReservationService>();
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
