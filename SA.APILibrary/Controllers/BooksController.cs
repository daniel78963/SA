using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SA.APILibrary.Data;
using SA.APILibrary.DTOs;
using SA.APILibrary.Entities;

namespace SA.APILibrary.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Policy = "AdminPolicy")]
    public class BooksController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IMapper _mapper;
        //private readonly ITimeLimitedDataProtector protectorLimitByTime;

        //public BooksController(ApplicationDbContext context, IMapper mapper,
        //    IDataProtectionProvider dataProtectionProvider)
        public BooksController(ApplicationDbContext context, IMapper mapper)
        {
            _context = context;
            _mapper = mapper;
            //protectorLimitByTime = dataProtectionProvider.CreateProtector("SA.APILibrary.BooksController").ToTimeLimitedDataProtector();
        }

        //[HttpGet("list/get-token")]
        //public async Task<IActionResult> GetTokenList()
        //{
        //    var text = Guid.NewGuid().ToString();
        //    var token = protectorLimitByTime.Protect(text, lifetime: TimeSpan.FromSeconds(30));
        //    //var ulr = Url.RouteUrl("GetBook", new { id = 1, token = token }, Request.Scheme, Request.Host.ToString());
        //    var ulr = Url.RouteUrl("GetListBooksUsingToken", new { token }, "https");
        //    //return Ok(new { Token = token });
        //    return Ok(new { ulr });
        //}

        //[HttpGet("list/{token}", Name = "GetListBooksUsingToken")]
        //[AllowAnonymous]
        //public async Task<ActionResult> GetListBooksUsingToken(string token)
        //{
        //    //El método Get() está protegido. Este GetListBooksUsingToken está protegido por un token que expira en 30 segundos. Si el token no es válido o ha expirado, se lanzará una excepción y se devolverá un error 400.
        //    // Sirve para darle acceso a alguien que no es admin a ver la lista de libros, pero solo por un tiempo limitado.
        //    try
        //    {
        //        protectorLimitByTime.Unprotect(token);
        //    }
        //    catch
        //    {
        //        ModelState.AddModelError(nameof(token), "Invalid or expired token");
        //        return ValidationProblem();
        //    }

        //    var books = await _context.Books
        //        .Include(x => x.Authors)
        //        .ToListAsync();
        //    var booksDto = _mapper.Map<IEnumerable<BookDTO>>(books);
        //    return Ok(booksDto);
        //}

        [HttpGet]
        [HttpGet("/authors")] //esto reempleazaria api/authors, pero no es recomendable, ya que se deberia de crear un nuevo controlador para authors y quedaria /api/authors
        [AllowAnonymous]
        public async Task<IEnumerable<BookDTO>> Get()
        {
            var books = await _context.Books
                .Include(x => x.Authors)
                .ToListAsync();
            var booksDto = _mapper.Map<IEnumerable<BookDTO>>(books);
            return booksDto;
        }

        [HttpGet("{id:int}", Name = "GetBook")] //api/autors/id?includeBooks=true
        [AllowAnonymous]
        public async Task<ActionResult<BookWithAuthorsDTO>> Get(int id)
        //public async Task<ActionResult<Book>> Get([FromRoute] int id, [FromQuery] bool includeBooks = false, [FromHeader] string? authorization)
        {
            var book = await _context.Books
                .Include(x => x.Authors)
                    .ThenInclude(x => x.Author)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (book is null)
            {
                return NotFound();
            }
            var bookDto = _mapper.Map<BookWithAuthorsDTO>(book);
            return Ok(bookDto);
        }

        ////[HttpGet("{title:alpha}")] //esto es para que solo acepte letras, si se pone un numero no lo aceptara 
        ////public async Task<IEnumerable<Book>> Get(string title)
        ////{
        ////    return await _context.Books
        ////        .Include(x => x.Author)
        ////        .Where(x => x.Title.Contains(title)).ToListAsync(); 
        ////}

        ////[HttpGet("{param1}/{param2?}")]
        //////public async Task<ActionResult> GetParam1Param2(string param1, string? param2)
        ////public async Task<ActionResult> GetParam1Param2(string param1, string param2 = "default")
        ////{
        ////    // Implementation for handling {param1}/{param2} route
        ////    return Ok(new { Param1 = param1, Param2 = param2 });
        ////}

        [HttpPost]
        public async Task<ActionResult> Post([FromBody] BookCreationDTO bookCreationDto)
        {
            if (bookCreationDto.AuthorIds is null || bookCreationDto.AuthorIds.Count == 0)
            {
                ModelState.AddModelError(nameof(bookCreationDto.AuthorIds), "Doesn't have create a book without authors");
                return ValidationProblem(ModelState);
            }

            var authorsIdsExists = await _context.Authors
                .Where(x => bookCreationDto.AuthorIds.Contains(x.Id))
                .Select(x => x.Id)
                .ToListAsync();

            if (authorsIdsExists.Count != bookCreationDto.AuthorIds.Count)
            {
                var invalidAuthorIds = bookCreationDto.AuthorIds.Except(authorsIdsExists).ToList();
                var invalidAuthorIdsString = string.Join(", ", invalidAuthorIds);
                ModelState.AddModelError(nameof(bookCreationDto.AuthorIds),
                    $"One or more provided AuthorIds are invalid: {invalidAuthorIdsString}");
                return ValidationProblem(ModelState);
            }

            var book = _mapper.Map<Book>(bookCreationDto);
            //already is more than one author, so we don't need to check if the author exists
            //var existingAuthor = await _context.Authors.AnyAsync(x => x.Id == book.AuthorId);

            //if (!existingAuthor)
            //{
            //    //return BadRequest("Invalid AuthorId");
            //    ModelState.AddModelError(nameof(Book.AuthorId), "Invalid AuthorId");
            //    return ValidationProblem(ModelState);
            //}
            AsignAuthorsOrder(book);

            _context.Add(book);
            await _context.SaveChangesAsync();
            //return Ok();
            var bookDto = _mapper.Map<BookDTO>(book);
            return new CreatedAtRouteResult("GetBook", new { id = book.Id }, bookDto);
        }

        private void AsignAuthorsOrder(Book book)
        {
            if (book.Authors is not null)
            {
                for (int i = 0; i < book.Authors.Count; i++)
                {
                    book.Authors[i].Order = i + 1;
                }
            }
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult> Put(int id, [FromBody] BookCreationDTO bookCreationDto)
        {
            if (bookCreationDto.AuthorIds is null || bookCreationDto.AuthorIds.Count == 0)
            {
                ModelState.AddModelError(nameof(bookCreationDto.AuthorIds), "Doesn't have create a book without authors");
                return ValidationProblem(ModelState);
            }

            var authorsIdsExists = await _context.Authors
                .Where(x => bookCreationDto.AuthorIds.Contains(x.Id))
                .Select(x => x.Id)
                .ToListAsync();

            if (authorsIdsExists.Count != bookCreationDto.AuthorIds.Count)
            {
                var invalidAuthorIds = bookCreationDto.AuthorIds.Except(authorsIdsExists).ToList();
                var invalidAuthorIdsString = string.Join(", ", invalidAuthorIds);
                ModelState.AddModelError(nameof(bookCreationDto.AuthorIds),
                    $"One or more provided AuthorIds are invalid: {invalidAuthorIdsString}");
                return ValidationProblem(ModelState);
            }

            //var book = _mapper.Map<Book>(bookCreationDto);
            //book.Id = id; // Set the Id of the book to the provided id

            //if (id != book.Id)
            //{
            //    return BadRequest("Differents Ids");
            //}

            //var existingAuthor = await _context.Authors.AnyAsync(x => x.Id == book.AuthorId);
            //if (!existingAuthor)
            //{
            //    return BadRequest("Invalid AuthorId");
            //}

            var existingBook = await _context.Books.Include(b => b.Authors).FirstOrDefaultAsync(x => x.Id == id);
            if (existingBook is null)
            {
                return NotFound();
            }

            //autoMapper will map the properties from bookCreationDto to existingBook, including the Authors collection
            existingBook = _mapper.Map(bookCreationDto, existingBook);
            AsignAuthorsOrder(existingBook);

            //_context.Entry(existingBook).CurrentValues.SetValues(book);
            _context.Update(existingBook);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult> Delete(int id)
        {
            //var booksDeleted = await _context.Books.Where(x => x.Id == id).ExecuteDeleteAsync();
            //if (booksDeleted == 0)
            //{
            //    return NotFound();
            //}

            var book = await _context.Books.FirstOrDefaultAsync(x => x.Id == id);

            if (book is null)
            {
                return NotFound();
            }
            _context.Books.Remove(book);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
