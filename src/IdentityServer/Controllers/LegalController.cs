using IdentityServer.Models.Base;
using IdentityServer.Services.Legal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IdentityServer.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class LegalController : ControllerBase
    {
        [HttpGet("{documentType}")]
        public IActionResult Get(string documentType)
        {
            var document = LegalDocumentCatalog.Find(documentType);
            return document == null
                ? NotFound(ApiResponse<LegalDocument>.Fail("DocumentNotFound"))
                : Ok(ApiResponse<LegalDocument>.Success(document));
        }
    }
}
