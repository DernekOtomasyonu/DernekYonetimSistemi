namespace Dernek.Common.Constants;

/// <summary>Claim tipleri - tek kaynak. Auth endpoint, TenantContext ve UI burayi kullanir.</summary>
public static class AppClaims
{
    public const string TenantId = "tenant_id";
    public const string TenantSlug = "tenant_slug";
    public const string TenantName = "tenant_name";
    public const string MemberId = "member_id";
    public const string ImpersonatingTenantId = "imp_tenant_id";
}

/// <summary>Rol adlari (Authorize rollerinde kullanilir).</summary>
public static class AppRoles
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string TenantAdmin = "TenantAdmin";
    public const string Member = "Member";
}

/// <summary>Routes - tek kaynak.</summary>
public static class AppRoutes
{
    public const string Landing = "/";
    public const string AdminLogin = "/admin/login";
    public const string AssociationLogin = "/association/login";
    public const string MemberLogin = "/member/login";
    public const string AdminHome = "/admin";
    public const string AssociationHome = "/association";
    public const string AssociationModule = "/association/modules/{slug}";
    public const string MemberHome = "/member";
    public const string AdminAssociations = "/admin/associations";
    public const string AdminMovements = "/admin/movements";
    public const string AdminAutomation = "/admin/automation";
    public const string AdminDonors = "/admin/donors";
    public const string AdminDonations = "/admin/donations";
    public const string MemberSacrificesProjects = "/member/sacrifices-projects";
    public const string MemberPayments = "/member/payments";
    public const string MemberProfile = "/member/profile";
    public const string PublicDonation = "/{slug}/donate";
    public static string PublicDonationPath(string slug) => PublicDonation.Replace("{slug}", Uri.EscapeDataString(slug), StringComparison.Ordinal);
    public const string AuthAdminLogin = "/auth/admin-login";
    public const string AuthAssociationLogin = "/auth/association-login";
    public const string AuthMemberLogin = "/auth/member-login";
    public const string AuthLogout = "/auth/logout";
    public const string AssociationSacrifice = "/association/modules/sacrifice-management";
    public static string AssociationSacrificePath(string? section = null) => string.IsNullOrEmpty(section)
        ? AssociationSacrifice : $"{AssociationSacrifice}/{section}";
    public const string AssociationSustainable = "/association/modules/sustainable-aid";
    public const string AssociationSustainableNew = AssociationSustainable + "/new";
    public static string AssociationSustainableProgramPath(Guid id) => $"{AssociationSustainable}/{id}";
    public static string AssociationSustainableDonationPath(Guid id) => $"{AssociationSustainableProgramPath(id)}/donations/new";
    public const string AssociationSettings = "/association/settings";
    public static string AssociationSettingPath(string section) => $"{AssociationSettings}/{section}";
    public static string AssociationModulePath(string slug) => slug == "settings" ? AssociationSettings : $"/association/modules/{slug}";
}

public static class DatabaseProviders
{
    public const string PostgreSql = "PostgreSql";
}
