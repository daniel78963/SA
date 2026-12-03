using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SA.APILibrary;
using SA.APILibrary.Entities;
using SA.APILibrary.Interfaces;
using SA.APILibrary.Repositories;
using SA.APILibrary.Services;

var builder = WebApplication.CreateBuilder(args);

var dicConfigurations = new Dictionary<string, string>
{
    { "test_dicConfigurations", "value of memory dictionary" }
};
builder.Configuration.AddInMemoryCollection(dicConfigurations!);

//Area de servicios 

//builder.Services.AddControllers();
builder.Services.AddDataProtection(); //esto es necesario para poder usar la protección de datos en la API, ya que si no se pone, no se puede usar la protección de datos, y no se pueden proteger los datos sensibles de la API. Esto es importante para poder proteger los datos sensibles de la API, como por ejemplo contraseñas, tokens, etc. Esto es especialmente importante en aplicaciones que manejan información sensible, como por ejemplo aplicaciones bancarias o de salud, donde el acceso a los datos sensibles puede tener consecuencias graves.

builder.Services.AddOptions<PersonOptions>()
    .Bind(builder.Configuration.GetSection(PersonOptions.Section))
    .ValidateDataAnnotations()
    .ValidateOnStart();
//.ValidateOnStart(); // this line is used to validate the options when the application starts. If the options are not valid, the application will not start and will throw an exception. This is useful to ensure that the application has valid configuration values before it starts running. It is especially useful for required options, as it will prevent the application from starting if the required options are not provided or are invalid.

builder.Services.AddOptions<RatesOptions>()
    .Bind(builder.Configuration.GetSection(RatesOptions.Section))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<PaymentProcess>(); //singleton because it is a service that will be used throughout the application and we want to keep the same instance of the service, so that when the rates change, the same instance of the service will be updated with the new rates. If we use transient or scoped, a new instance of the service will be created each time it is requested, and the rates will not be updated in the new instance. This is because transient and scoped services are created per request, and when a new request is made, a new instance of the service is created, and the old instance is discarded. Therefore, we use singleton to keep the same instance of the service throughout the application.

var AllowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()!;
//builder.Services.AddCors(options =>
//{
//    options.AddDefaultPolicy(policy =>
//    {
//        policy.AllowAnyOrigin()
//              .AllowAnyMethod()
//              .AllowAnyHeader();
//    });
//});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(AllowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .WithExposedHeaders("my-header");
    });
});

builder.Services.AddAutoMapper(cfg => { }, typeof(Program).Assembly);

builder.Services.AddTransient<TransientService>();
builder.Services.AddScoped<ScopedService>();
builder.Services.AddSingleton<SingletonService>();

builder.Services.AddSingleton<IRepositoryValues, RepositoryValues>();
//builder.Services.AddTransient<IRepositoryValues, RepositoryValuesOracle>();

//builder.Services.AddControllers().AddJsonOptions(options =>
//{
//    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles; //esto es temporal para ignorar el error de referencia cíclica que se produce al serializar los objetos Author y Book, ya que ambos tienen una relación de uno a muchos. Esto es un problema común en las aplicaciones que utilizan Entity Framework Core y se puede solucionar de varias maneras, como por ejemplo utilizando DTOs (Data Transfer Objects) o configurando la serialización para ignorar las referencias cíclicas. Se deben usar DTOs
//}); // se comenta pq ya devolvemos DTOs y no las entidades directamente, por lo que no hay problema de referencia cíclica. Se deja comentado para recordar que se puede usar en caso de que se devuelvan entidades directamente.

builder.Services.AddControllers().AddNewtonsoftJson();

builder.Services.AddDbContext<SA.APILibrary.Data.ApplicationDbContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
});

// Identity
builder.Services.AddIdentityCore<User>()
    .AddEntityFrameworkStores<SA.APILibrary.Data.ApplicationDbContext>()
    .AddDefaultTokenProviders();
builder.Services.AddScoped<UserManager<User>>(); // esto es necesario para poder crear usuarios y roles, ya que UserManager es el servicio que se encarga de manejar los usuarios y sus roles.
builder.Services.AddScoped<SignInManager<User>>(); // autenticar usuarios
builder.Services.AddHttpContextAccessor(); // acceder al contexto HTTP desde cualquier clase.

builder.Services.AddTransient<IUserServices, UserServices>();

builder.Services.AddAuthentication().AddJwtBearer(options =>
{
    options.MapInboundClaims = false; // esto es necesario para que los claims que vienen en el token no se mapeen a los claims de la identidad, ya que si se mapean, se pierden los claims originales y se reemplazan por los claims de la identidad. Esto es importante para poder acceder a los claims originales del token, ya que si se mapean, no se pueden acceder a ellos.
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!)),
        ClockSkew = TimeSpan.Zero // esto es necesario para que el token no tenga un tiempo de vida adicional, ya que si se tiene un tiempo de vida adicional, el token puede ser usado después de su expiración, lo que puede ser un problema de seguridad. Esto es importante para poder invalidar el token inmediatamente después de su expiración, y evitar que sea usado después de su expiración. Esto es especialmente importante en aplicaciones que manejan información sensible, como por ejemplo aplicaciones bancarias o de salud, donde el uso de un token expirado puede tener consecuencias graves.
    }; // Con esto decimos cuales tokens son válidos y cuales no, y que se deben validar los claims del token para poder acceder a los recursos protegidos de la API. Esto es importante para poder proteger la API y evitar que usuarios no autorizados accedan a los recursos protegidos.
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("isadmin", policy => policy.RequireClaim("isadmin")); // esto es necesario para poder proteger los endpoints de la API, ya que si no se protege, cualquier usuario puede acceder a ellos. Esto es importante para poder proteger los recursos de la API y evitar que usuarios no autorizados accedan a ellos. Esto es especialmente importante en aplicaciones que manejan información sensible, como por ejemplo aplicaciones bancarias o de salud, donde el acceso a los recursos protegidos puede tener consecuencias graves.
});
//builder.Services.AddTransient<IServiceHash, ServiceHash>(); //esto es necesario para poder usar el servicio de hash en la API, ya que si no se pone, no se puede usar el servicio de hash, y no se pueden proteger los datos sensibles de la API. Esto es importante para poder proteger los datos sensibles de la API, como por ejemplo contraseñas, tokens, etc. Esto es especialmente importante en aplicaciones que manejan información sensible, como por ejemplo aplicaciones bancarias o de salud, donde el acceso a los datos sensibles puede tener consecuencias graves.

//ValidateIssuer = true,
//        ValidateAudience = true,
//        ValidateLifetime = true,
//        ValidateIssuerSigningKey = true,
//        ValidIssuer = builder.Configuration["Jwt:Issuer"],
//        ValidAudience = builder.Configuration["Jwt:Audience"],
//      IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "API Library",
        Description = "API Library for managing books and authors",
        Contact = new OpenApiContact
        {
            Name = "Daniel Ramirez",
            Email = "",
            Url = new Uri("https://yourwebsite.com")
        },
        License = new OpenApiLicense
        {
            Name = "MIT License",
            Url = new Uri("https://opensource.org/licenses/MIT")
        },
        Version = "v1"
    });

    // Add security definition for JWT Bearer token
    //options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    //{
    //    Name = "Authorization",
    //    Type = SecuritySchemeType.Http,
    //    Scheme = "bearer",
    //    BearerFormat = "JWT",
    //    In = ParameterLocation.Header,
    //    Description = "JWT Authorization header using the Bearer scheme."
    //});
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Authorization header using the Bearer scheme."
    });
    //options.AddSecurityRequirement(new OpenApiSecurityRequirement
    //{
    //    {
    //        new OpenApiSecurityScheme
    //        {
    //            Reference = new Microsoft.OpenApi.Models.OpenApiReference
    //            {
    //                Type = ReferenceType.SecurityScheme,
    //                Id = "Bearer"
    //            }
    //        },
    //        new string[]{ }
    //    }
    //});
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var app = builder.Build();

//Area de middlewares 

//app.MapGet("/", () => "Hello World!");

//app.Use(async (context, next) =>
//{
//    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
//    logger.LogInformation("Handling request: {Method} {Path}", context.Request.Method, context.Request.Path);
//    await next.Invoke(); //Esto permite continuar con la ejecución del siguiente middleware en la cadena de middlewares (MapControllers();). Si no se llama a next.Invoke(), la solicitud se detendrá y no se ejecutarán los siguientes middlewares, lo que puede resultar en una respuesta incompleta o en un error.
//    logger.LogInformation("Finished handling request. Status: {StatusCode}", context.Response.StatusCode);
//}); 
//app.UseLogRequestMiddleware(); //esto reemplaza las líneas de arriba. Esto es un middleware que se encarga de loguear las peticiones que llegan a la API, y el status code de la respuesta. Se puede usar para debuggear la API y ver que peticiones llegan y que respuestas se envían. Se puede usar para medir el rendimiento de la API y ver que peticiones tardan más en procesarse. Se puede usar para detectar errores en la API y ver que peticiones generan errores. Se puede usar para auditar la API y ver que peticiones se hacen a la API. Se puede usar para monitorear la API y ver que peticiones se hacen a la API. Se puede usar para analizar la API y ver que peticiones se hacen a la API. Se puede usar para optimizar la API y ver que peticiones se hacen a la API. Se puede usar para mejorar la API y ver que peticiones se hacen a la API. Se puede usar para escalar la API y ver que peticiones se hacen a la API. Se puede usar para mantener la API y ver que peticiones se hacen a la API. Se puede usar para evolucionar la API y ver que peticiones se hacen a la API. Se puede usar para innovar en la API y ver que peticiones se hacen a la API. Se puede usar para transformar la API y ver que peticiones se hacen a la API. Se puede usar para revolucionar la API y ver que peticiones se hacen a la API. Se puede usar para cambiar el mundo con la API y ver que peticiones se hacen a la API.

//app.Use(async (context, next) =>
//{
//    //if (context.Request.Path.StartsWith("/api/"))
//    if (context.Request.Path == "/bloqueado")
//    {
//        context.Response.StatusCode = 403; // Forbidden
//        await context.Response.WriteAsync("Access to this resource is forbidden.");
//    }
//    else
//    {
//        await next.Invoke();
//    }
//});
//app.UseBlockRequestMiddleware(); //esto reemplaza las líneas de arriba. Esto es un middleware que se encarga de bloquear las peticiones que llegan a la API, y el status code de la respuesta. Se puede usar para bloquear peticiones maliciosas, o para bloquear peticiones que no cumplen con ciertos requisitos. Se puede usar para bloquear peticiones que no tienen autorización, o para bloquear peticiones que no tienen autenticación. Se puede usar para bloquear peticiones que no tienen permisos, o para bloquear peticiones que no tienen roles. Se puede usar para bloquear peticiones que no tienen claims, o para bloquear peticiones que no tienen scopes. Se puede usar para bloquear peticiones que no tienen tokens, o para bloquear peticiones que no tienen cookies. Se puede usar para bloquear peticiones que no tienen headers, o para bloquear peticiones que no tienen query strings. Se puede usar para bloquear peticiones que no tienen body, o para bloquear peticiones que no tienen form data. Se puede usar para bloquear peticiones que no tienen files, o para bloquear peticiones que no tienen streams. Se puede usar para bloquear peticiones que no tienen websockets, o para bloquear peticiones que no tienen server-sent events. Se puede usar para bloquear peticiones que no tienen gRPC, o para bloquear peticiones que no tienen SignalR. Se puede usar para bloquear peticiones que no tienen GraphQL, o para bloquear peticiones que no tienen OData. Se puede usar para bloquear peticiones que no tienen REST, o para bloquear peticiones que no tienen SOAP. Se puede usar para bloquear peticiones que no tienen XML, o para bloquear peticiones que no tienen JSON. Se puede usar para bloquear peticiones que no tienen CSV, o para bloquear peticiones que no tienen YAML. Se puede usar para bloquear peticiones que no tienen Protobuf, o para bloquear peticiones que no tienen Avro. Se puede usar para bloquear peticiones que no tienen Thrift, o para bloquear peticiones que no tienen Cap'n Proto. Se puede usar para bloquear peticiones que no tienen FlatBuffers, o para bloquear peticiones que no tienen MessagePack.

//app.Use(async (context, next) =>
//{
//    //context.Response.Headers.Add("X-Content-Type-Options", "nosniff"); //esto es necesario para evitar que el navegador haga sniffing del tipo de contenido de la respuesta, y así evitar ataques de tipo MIME sniffing. Esto es importante para evitar que el navegador ejecute código malicioso que se encuentre en la respuesta, y así evitar ataques de tipo XSS (Cross-Site Scripting). Esto es especialmente importante en aplicaciones que manejan información sensible, como por ejemplo aplicaciones bancarias o de salud, donde el acceso a la API desde otros orígenes puede tener consecuencias graves.+
//    context.Response.Headers.Append("my-header", "value");
//    await next();
//});

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors(); //esto es necesario para que la API pueda ser consumida desde cualquier origen, ya que si no se pone, la API solo puede ser consumida desde el mismo origen, y no desde otros orígenes. Esto es importante para poder consumir la API desde aplicaciones web, móviles o de escritorio que estén en otros orígenes. Esto es especialmente importante en aplicaciones que manejan información sensible, como por ejemplo aplicaciones bancarias o de salud, donde el acceso a la API desde otros orígenes puede tener consecuencias graves.
app.MapControllers(); //le estamos diciendo que usemos los controladores para dar respuestas a las peticiones que lleguen a la API

app.Run();
