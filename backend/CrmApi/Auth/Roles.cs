namespace CrmApi.Auth;

/// <summary>Role names used in [Authorize(Roles = ...)] (must match UserRole enum names).</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string SalesRep = "SalesRep";
    public const string AdminOrSalesRep = Admin + "," + SalesRep;
}
