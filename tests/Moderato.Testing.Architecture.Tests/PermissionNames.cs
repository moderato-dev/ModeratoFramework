using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class PermissionNames : IDisposable
{
    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Module_area_action_in_kebab_case_conforms() =>
        ModuleConventions.For(module => module.ApplicationContracts(Contracts("""
            public const string AccountsOpen = "banking.accounts.open";
            public const string AccountsReadOwn = "banking.accounts.read-own";
            public const string Read = "banking.read";
            """))).PermissionNamesFollowTheFormat("banking");

    [Fact]
    public void A_permission_of_another_module_is_listed()
    {
        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.ApplicationContracts(Contracts("""
                public const string AccountsOpen = "banking.accounts.open";
                public const string HallsCreate = "catalog.halls.create";
                """))).PermissionNamesFollowTheFormat("banking"));

        Assert.Contains("catalog.halls.create", message, StringComparison.Ordinal);
        Assert.DoesNotContain("banking.accounts.open", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("banking.Accounts.open")]
    [InlineData("banking.accounts.read_own")]
    [InlineData("banking.accounts.read--own")]
    [InlineData("banking.accounts.-open")]
    [InlineData("banking")]
    [InlineData("banking.accounts.open.now")]
    [InlineData("banking..open")]
    public void A_name_that_is_not_lowercase_kebab_case_with_two_or_three_segments_is_listed(string permission)
    {
        var message = Violations.Of(() =>
            ModuleConventions.For(
                module => module.ApplicationContracts(Contracts($"public const string Bad = \"{permission}\";")))
                .PermissionNamesFollowTheFormat("banking"));

        Assert.Contains(permission, message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constants_of_classes_other_than_the_module_permission_class_are_ignored() =>
        ModuleConventions.For(module => module.ApplicationContracts(_sample.Add("Banking.Application.Contracts", """
            namespace Banking.Application.Contracts
            {
                public static class BankingPermissions { public const string AccountsOpen = "banking.accounts.open"; }
                public static class BankingRoutes { public const string Accounts = "/accounts"; }
                public static class ExternalRolePermissions { public const string Admin = "Admin"; }
            }
            """))).PermissionNamesFollowTheFormat("banking");

    [Fact]
    public void The_permissions_listed_in_All_are_checked_too_so_feature_permission_classes_are_covered()
    {
        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.ApplicationContracts(_sample.Add("Banking.Application.Contracts", """
                namespace Banking.Application.Contracts
                {
                    public static class OpenAccountPermissions { public const string Required = "banking.accounts.open"; }
                    public static class CloseAccountPermissions { public const string Required = "Banking.Accounts.Close"; }
                    public static class BankingPermissions
                    {
                        public static System.Collections.Generic.IReadOnlyList<string> All { get; } = [OpenAccountPermissions.Required, CloseAccountPermissions.Required];
                    }
                }
                """))).PermissionNamesFollowTheFormat("banking"));

        Assert.Contains("Banking.Accounts.Close", message, StringComparison.Ordinal);
        Assert.DoesNotContain("banking.accounts.open", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_kebab_case_module_name_finds_its_pascal_case_permission_class() =>
        ModuleConventions.For(module => module.ApplicationContracts(_sample.Add("Ticket.Desk.Application.Contracts", """
            namespace Ticket.Desk.Application.Contracts
            {
                public static class TicketDeskPermissions { public const string TicketsOpen = "ticket-desk.tickets.open"; }
            }
            """))).PermissionNamesFollowTheFormat("ticket-desk");

    [Theory]
    [InlineData("customerCare", "CustomerCare", "customer-care")]
    [InlineData("hrModule", "HRModule", "hr-module")]
    [InlineData("oAuth2Clients", "OAuth2Clients", "o-auth-2-clients")]
    public void A_module_name_of_more_words_is_kebab_case_in_its_permissions(
        string module,
        string project,
        string prefix) =>
        ModuleConventions.For(m => m.ApplicationContracts(_sample.Add($"{project}.Application.Contracts", $$"""
            namespace {{project}}.Application.Contracts
            {
                public static class {{project}}Permissions { public const string Open = "{{prefix}}.tickets.open"; }
            }
            """))).PermissionNamesFollowTheFormat(module);

    [Fact]
    public void A_new_module_whose_permission_class_is_still_empty_conforms() =>
        ModuleConventions.For(module => module.ApplicationContracts(Contracts(""))).PermissionNamesFollowTheFormat(
            "banking");

    [Fact]
    public void Contracts_without_the_module_permission_class_are_a_failure_not_a_pass() =>
        Assert.Throws<InvalidOperationException>(() => ModuleConventions.For(module => module.ApplicationContracts(
            _sample.Add("Banking.Application.Contracts", """
            namespace Banking.Application.Contracts
            {
                public static class BankingRoutes { public const string Accounts = "/accounts"; }
                public static class CatalogPermissions { public const string HallsCreate = "catalog.halls.create"; }
            }
            """))).PermissionNamesFollowTheFormat("banking"));

    private System.Reflection.Assembly Contracts(string constants) =>
        _sample.Add("Banking.Application.Contracts", $$"""
            namespace Banking.Application.Contracts
            {
                public static class BankingPermissions
                {
                    {{constants}}
                }
            }
            """);
}
