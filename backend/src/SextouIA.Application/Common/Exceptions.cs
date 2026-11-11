namespace SextouIA.Application.Common;

// Erros esperados das regras de negócio. A API converte cada um no status HTTP correspondente.

/// <summary>Regra de negócio violada (HTTP 400).</summary>
public class BusinessRuleException(string message) : Exception(message);

/// <summary>Credenciais inválidas (HTTP 401).</summary>
public class UnauthorizedException(string message) : Exception(message);

/// <summary>Recurso não encontrado (HTTP 404).</summary>
public class NotFoundException(string message) : Exception(message);

/// <summary>Conflito com dado existente, como e-mail repetido (HTTP 409).</summary>
public class ConflictException(string message) : Exception(message);
