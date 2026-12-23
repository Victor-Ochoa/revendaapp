using Mediator;

using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Auth.Login;

/// <summary>Comando para autenticar um usuário com e-mail e senha.</summary>
/// <remarks>
/// É <see cref="IIsentoDeAssinaturaVencida"/>: o login <b>nunca</b> pode ser bloqueado pela
/// assinatura. Um usuário com cookie "Lembrar-me" de uma empresa vencida, ou o super admin que
/// precisa entrar para cobrar, precisa autenticar para depois regularizar — recusar o login o deixa
/// sem saída nenhuma (era 500 na tela de login).
/// </remarks>
public sealed record LoginCommand(string Email, string Password, bool RememberMe)
    : ICommand<LoginResult>, IIsentoDeAssinaturaVencida;