using System.Text.Json;
using IdentityServer.Controllers;
using IdentityServer.Models.Base;
using IdentityServer.Models.Dto.User;
using IdentityServer.Models.Enums;
using IdentityServer.Services.Legal;
using IdentityServer.Services.User;
using Microsoft.AspNetCore.Mvc;

namespace IdentityServer.Tests;

public class LegalDocumentTests
{
    private const string TermsHash = "ac26e7dd4bfde28b9629ed343b210c6ad64c7cb2882ef841b5a5c2427170c481";
    private const string PrivacyHash = "00b90f7377c5f3628a53b0e08ebfa33a283d685c5c33a0447315db2a097f6080";
    private const string CurrentVersion = "2026-08-29";

    private static List<ConsentAcceptanceDto> Accepted(string version = CurrentVersion, string termsHash = TermsHash, string privacyHash = PrivacyHash) => new()
    {
        new ConsentAcceptanceDto { DocumentType = "TermsOfUse", Version = version, ContentHash = termsHash },
        new ConsentAcceptanceDto { DocumentType = "PrivacyPolicy", Version = version, ContentHash = privacyHash },
    };

    [Theory]
    [InlineData("TermsOfUse", TermsHash)]
    [InlineData("PrivacyPolicy", PrivacyHash)]
    public void The_catalog_hash_equals_the_hash_the_web_computed_for_the_same_text(string type, string webHash)
    {
        var document = LegalDocumentCatalog.Find(type);

        Assert.Equal(webHash, document.ContentHash);
        Assert.Equal(CurrentVersion, document.Version);
    }

    [Fact]
    public void Every_consent_document_type_has_a_document_with_sections()
    {
        foreach (var type in Enum.GetNames(typeof(ConsentDocumentType)))
            Assert.NotEmpty(LegalDocumentCatalog.Find(type).Sections);
    }

    [Fact]
    public void More_documents_than_the_limit_are_refused_even_when_the_required_ones_are_among_them()
    {
        var documents = Accepted();
        documents.AddRange(Enumerable.Range(0, 9).Select(_ => new ConsentAcceptanceDto { DocumentType = "TermsOfUse", Version = CurrentVersion }));

        Assert.Null(UserService.ResolveRegistrationConsents(documents, out var error));
        Assert.Equal(UserService.ConsentRequiredMessage, error);
    }

    [Theory]
    [InlineData("termsofuse")]
    [InlineData("1")]
    [InlineData("TermsOfUse ")]
    public void A_document_type_that_is_not_the_exact_name_does_not_satisfy_the_requirement(string type)
    {
        var documents = Accepted();
        documents[0].DocumentType = type;

        Assert.Null(UserService.ResolveRegistrationConsents(documents, out var error));
        Assert.Equal(UserService.ConsentRequiredMessage, error);
    }

    [Fact]
    public void The_same_type_twice_does_not_replace_the_missing_one()
    {
        var documents = Accepted();
        documents[1].DocumentType = "TermsOfUse";

        Assert.Null(UserService.ResolveRegistrationConsents(documents, out var error));
        Assert.Equal(UserService.ConsentRequiredMessage, error);
    }

    [Fact]
    public void An_unknown_document_type_is_not_found()
    {
        Assert.Null(LegalDocumentCatalog.Find("999"));
        Assert.Null(LegalDocumentCatalog.Find(null));
    }

    [Fact]
    public void Registration_refuses_a_hash_that_differs_from_the_text_IdS_holds_even_with_the_current_version()
    {
        var resolved = UserService.ResolveRegistrationConsents(Accepted(termsHash: "x"), out var error);

        Assert.Null(resolved);
        Assert.Equal("ConsentOutdated", error);
    }

    [Fact]
    public void Registration_refuses_an_acceptance_that_did_not_echo_the_hash()
    {
        var resolved = UserService.ResolveRegistrationConsents(Accepted(privacyHash: null!), out var error);

        Assert.Null(resolved);
        Assert.Equal(UserService.ConsentRequiredMessage, error);
    }

    [Fact]
    public void Registration_accepts_the_echoed_hash_in_any_letter_case_and_records_the_catalog_one()
    {
        var resolved = UserService.ResolveRegistrationConsents(Accepted(termsHash: TermsHash.ToUpperInvariant()), out _);

        Assert.Equal(new[] { TermsHash, PrivacyHash }, resolved.Select(d => d.ContentHash));
    }

    [Fact]
    public void Registration_refuses_a_version_that_is_not_the_current_one_with_a_stable_code()
    {
        var resolved = UserService.ResolveRegistrationConsents(Accepted("2026-01-01"), out var error);

        Assert.Null(resolved);
        Assert.Equal("ConsentOutdated", error);
    }

    [Fact]
    public void Registration_without_the_required_documents_keeps_the_required_message()
    {
        Assert.Null(UserService.ResolveRegistrationConsents(new List<ConsentAcceptanceDto>(), out var error));
        Assert.Equal(UserService.ConsentRequiredMessage, error);
        Assert.Null(UserService.ResolveRegistrationConsents(Accepted().Take(1).ToList(), out error));
        Assert.Equal(UserService.ConsentRequiredMessage, error);
    }

    [Fact]
    public void The_endpoint_serves_the_text_with_the_hash_clients_must_echo_and_answers_404_for_an_unknown_type()
    {
        var controller = new LegalController();

        var found = Assert.IsType<OkObjectResult>(controller.Get("TermsOfUse"));
        var json = JsonSerializer.Serialize(((ApiResponse<LegalDocument>)found.Value!).Data);

        Assert.Contains("ContentHash", json);
        Assert.Contains("\"Sections\"", json);
        Assert.IsType<NotFoundObjectResult>(controller.Get("999"));
    }
}
