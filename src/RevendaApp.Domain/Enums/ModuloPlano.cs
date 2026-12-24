namespace RevendaApp.Domain.Enums;

/// <summary>
/// Módulo funcional do app sujeito a plano. Cada handler de domínio que pertence a um módulo
/// restrito chama <c>ExigirModuloAsync</c> com o valor correspondente — é o limite real no
/// servidor (a UI apenas desabilita o botão).
/// </summary>
public enum ModuloPlano
{
    /// <summary>Registrar vendas (liberado em todos os planos).</summary>
    Vendas,

    /// <summary>Cadastro e consulta de clientes (liberado em todos os planos).</summary>
    Clientes,

    /// <summary>Cadastro e movimentação de estoque (liberado em todos os planos).</summary>
    Estoque,

    /// <summary>Dashboard e relatório do mês (liberado em todos os planos).</summary>
    Dashboard,

    /// <summary>Fiado, saldo devedor e pagamento de cliente (Prata+).</summary>
    Fiado,

    /// <summary>Controle de vasilhames e empréstimos (Prata+).</summary>
    Vasilhames,

    /// <summary>Recorrência de compra / aviso de recompra (Prata+).</summary>
    Recorrencia,

    /// <summary>Relatório de vendas por período livre (Prata+).</summary>
    RelatorioPeriodo,

    /// <summary>Módulo de despesas, veículos, funcionários e tipos (Ouro).</summary>
    Despesas,

    /// <summary>Configuração do cliente de portaria (Ouro).</summary>
    ClientePortaria,
}