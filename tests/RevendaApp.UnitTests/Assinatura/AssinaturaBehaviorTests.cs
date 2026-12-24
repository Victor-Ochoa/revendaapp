using Mediator;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Behaviors;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.UnitTests.Assinatura;

/// <summary>
/// O <see cref="AssinaturaBehavior{TMessage,TResponse}"/> é a única barreira que impede a empresa
/// vencida de gravar e a empresa no plano errado de usar um módulo. Ele roda antes do handler e
/// lança; sem ele, todo comando de escrita passaria.
/// </summary>
public class AssinaturaBehaviorTests
{
    [Fact]
    public async Task Comando_que_exige_modulo_bloqueado_falha_sem_chamar_o_handler()
    {
        // Plano libera só o núcleo (Vendas): Fiado fica bloqueado.
        var contexto = new AssinaturaContextFake(liberado: ModuloPlano.Vendas, podeEscrever: true);
        var behavior = new AssinaturaBehavior<ComandoDeFiadoFake, int>(contexto);
        var chamou = false;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await behavior.Handle(
                new ComandoDeFiadoFake(),
                (_, _) => { chamou = true; return new ValueTask<int>(1); },
                CancellationToken.None));

        Assert.Contains("plano Prata", ex.Message);
        Assert.False(chamou);
    }

    [Fact]
    public async Task Mensagem_de_modulo_de_plano_ouro_cita_o_plano_ouro()
    {
        var contexto = new AssinaturaContextFake(liberado: ModuloPlano.Fiado, podeEscrever: true);
        var behavior = new AssinaturaBehavior<ComandoDeDespesaFake, int>(contexto);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await behavior.Handle(
                new ComandoDeDespesaFake(),
                (_, _) => new ValueTask<int>(1),
                CancellationToken.None));

        Assert.Contains("plano Ouro", ex.Message);
    }

    [Fact]
    public async Task Comando_de_modulo_liberado_chega_ao_handler()
    {
        var contexto = new AssinaturaContextFake(liberado: ModuloPlano.Fiado, podeEscrever: true);
        var behavior = new AssinaturaBehavior<ComandoDeFiadoFake, int>(contexto);

        var resultado = await behavior.Handle(
            new ComandoDeFiadoFake(),
            (_, _) => new ValueTask<int>(7),
            CancellationToken.None);

        Assert.Equal(7, resultado);
    }

    [Fact]
    public async Task Assinatura_vencida_bloqueia_qualquer_comando_de_escrita()
    {
        var contexto = new AssinaturaContextFake(liberado: null, podeEscrever: false);
        var behavior = new AssinaturaBehavior<ComandoDeVendaFake, int>(contexto);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await behavior.Handle(
                new ComandoDeVendaFake(),
                (_, _) => new ValueTask<int>(1),
                CancellationToken.None));

        Assert.Contains("assinatura", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Comando_de_leitura_nao_e_afetado_por_assinatura_vencida()
    {
        var contexto = new AssinaturaContextFake(liberado: null, podeEscrever: false);
        var behavior = new AssinaturaBehavior<ConsultaFake, int>(contexto);

        var resultado = await behavior.Handle(
            new ConsultaFake(),
            (_, _) => new ValueTask<int>(42),
            CancellationToken.None);

        Assert.Equal(42, resultado);
    }

    /// <summary>
    /// "Voltar à central" é a saída de emergência do super admin. Sem esta isenção, um super admin
    /// que entrou como uma empresa vencida fica PRESO nela: não escreve nada e o próprio comando de
    /// volta é recusado por "somente leitura" — quem cobra o cliente não consegue voltar para cobrar.
    /// </summary>
    [Fact]
    public async Task Comando_isento_da_assinatura_vencida_chega_ao_handler()
    {
        var contexto = new AssinaturaContextFake(liberado: null, podeEscrever: false);
        var behavior = new AssinaturaBehavior<ComandoIsentoFake, int>(contexto);

        var resultado = await behavior.Handle(
            new ComandoIsentoFake(),
            (_, _) => new ValueTask<int>(99),
            CancellationToken.None);

        Assert.Equal(99, resultado);
    }

    /// <summary>
    /// O login também é isento: com um cookie "Lembrar-me" de empresa vencida o usuário precisa
    /// autenticar para poder regularizar. Bloquear o login não protege nada — só tranca a porta.
    /// </summary>
    [Fact]
    public async Task Login_nao_e_bloqueado_por_assinatura_vencida()
    {
        var contexto = new AssinaturaContextFake(liberado: null, podeEscrever: false);
        var behavior = new AssinaturaBehavior<RevendaApp.Web.Features.Auth.Login.LoginCommand, int>(contexto);

        var resultado = await behavior.Handle(
            new RevendaApp.Web.Features.Auth.Login.LoginCommand("a@b.c", "x", false),
            (_, _) => new ValueTask<int>(1),
            CancellationToken.None);

        Assert.Equal(1, resultado);
    }

    /// <summary>
    /// A isenção é só do bloco de "vencida": um comando isento que também declare módulo continua
    /// sujeito à regra do plano (não é passe livre para tudo).
    /// </summary>
    [Fact]
    public async Task Comando_isento_continua_sujeito_a_regra_de_modulo()
    {
        var contexto = new AssinaturaContextFake(liberado: null, podeEscrever: false);
        var behavior = new AssinaturaBehavior<ComandoIsentoComModuloFake, int>(contexto);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await behavior.Handle(
                new ComandoIsentoComModuloFake(),
                (_, _) => new ValueTask<int>(1),
                CancellationToken.None));

        Assert.Contains("plano", ex.Message);
    }

    /// <summary>Contexto falso: o behavior só consulta estas decisões.</summary>
    private sealed class AssinaturaContextFake(ModuloPlano? liberado, bool podeEscrever) : IAssinaturaContext
    {
        public PlanoAssinatura Plano => PlanoAssinatura.Gratis;

        public StatusAssinatura Status => StatusAssinatura.Ativa;

        public bool PodeEscrever => podeEscrever;

        public bool ModoCentral => false;

        public bool PermiteModulo(ModuloPlano modulo) => liberado == modulo;

        public ValueTask<Empresa?> ObterAsync(CancellationToken cancellationToken = default) =>
            new((Empresa?)null);
    }

    public sealed record ComandoDeFiadoFake : ICommand<int>, IExigeModuloPlano
    {
        public ModuloPlano Modulo => ModuloPlano.Fiado;
    }

    public sealed record ComandoDeDespesaFake : ICommand<int>, IExigeModuloPlano
    {
        public ModuloPlano Modulo => ModuloPlano.Despesas;
    }

    public sealed record ComandoDeVendaFake : ICommand<int>;

    public sealed record ComandoIsentoFake : ICommand<int>, IIsentoDeAssinaturaVencida;

    public sealed record ComandoIsentoComModuloFake : ICommand<int>, IIsentoDeAssinaturaVencida, IExigeModuloPlano
    {
        public ModuloPlano Modulo => ModuloPlano.Despesas;
    }

    public sealed record ConsultaFake : IQuery<int>;
}