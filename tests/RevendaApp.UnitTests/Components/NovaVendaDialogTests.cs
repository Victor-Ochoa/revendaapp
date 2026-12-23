using Bunit;

using Mediator;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

using MudBlazor;
using MudBlazor.Services;

using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common;
using RevendaApp.Web.Features.Assinatura;
using RevendaApp.Web.Features.Estoque.Listar;
using RevendaApp.Web.Features.Vendas.NovaVenda;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// Uma falha de negócio na venda (estoque insuficiente, cliente inexistente) precisa virar
/// <b>mensagem na modal</b> — não exceção no circuito. No Blazor Server, exceção não tratada
/// derruba a conexão e o operador perde a venda inteira que estava montando.
/// </summary>
/// <remarks>
/// O comportamento já existe em <c>ConfirmarAsync</c> (o <c>catch (InvalidOperationException)</c>
/// grava em <c>_errorMessage</c>, renderizado num <c>MudAlert Severity=Error</c>). O teste existe
/// para <b>travá-lo</b>: um refactor que remova o catch ou o alerta derruba este teste, e não o
/// operador.
/// </remarks>
public class NovaVendaDialogTests
{
    private const string MensagemDeNegocio = "Estoque insuficiente para o produto Gás 13kg.";

    /// <summary>
    /// Caminho crítico: o handler recusa a venda com <see cref="InvalidOperationException"/> (regra
    /// de negócio), a mensagem aparece na tela e o diálogo <b>continua aberto</b> — o operador
    /// corrige a quantidade e tenta de novo, sem remontar a venda do zero.
    /// </summary>
    [Fact]
    public async Task Falha_de_negocio_mostra_mensagem_em_vez_de_derrubar_o_circuito()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        var sender = new SenderQueRecusaVenda();
        ctx.Services.AddSingleton<ISender>(sender);
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var (_, cut) = RenderDialogo(ctx);

        cut.Find("button.mud-button-filled").Click();

        cut.WaitForAssertion(() => Assert.Contains(MensagemDeNegocio, cut.Markup, StringComparison.Ordinal));
        Assert.Contains("mud-alert-text-error", cut.Markup, StringComparison.Ordinal);

        // O diálogo não foi fechado: continua renderizado com o botão de confirmar disponível, e a
        // tentativa chegou de fato ao handler (a falha veio da regra de negócio, não do clique).
        Assert.Equal(1, sender.VendasTentadas);
        Assert.Contains("Registrar Venda", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// Controle positivo do teste acima: com o mesmo cenário de cliente/produto e um handler que
    /// aceita, nenhuma mensagem de erro aparece — a asserção do teste anterior não passa por
    /// vacuidade (o texto só existe quando há falha).
    /// </summary>
    [Fact]
    public async Task Venda_aceita_nao_mostra_mensagem_de_erro()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderQueRecusaVenda(falhar: false));
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var (provider, dialogo) = RenderDialogo(ctx);

        dialogo.Find("button.mud-button-filled").Click();

        // Sucesso fecha o diálogo: o componente sai da árvore e o provider deixa de renderizar a
        // modal. A ausência da mensagem de erro é verificada no markup do provider (que sobrevive),
        // sem tocar no componente já descartado.
        provider.WaitForAssertion(() => Assert.DoesNotContain("Registrar Venda", provider.Markup, StringComparison.Ordinal));
        Assert.DoesNotContain(MensagemDeNegocio, provider.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// Sem funcionário correspondente ao usuário logado, o seletor abre <b>vazio</b> — nunca
    /// pré-selecionando o primeiro da lista. A lista chega ordenada por turno, então "o primeiro"
    /// costuma ser outra pessoa: pré-selecionar por posição gravaria a venda no nome errado sem o
    /// operador perceber (a modal não pergunta de novo).
    /// </summary>
    [Fact]
    public async Task Vendedor_nao_e_preselecionado_quando_ninguem_da_lista_e_o_usuario_logado()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        var sender = new SenderQueRecusaVenda(falhar: false, usuarioLogadoNaLista: false);
        ctx.Services.AddSingleton<ISender>(sender);
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var (_, dialogo) = RenderDialogo(ctx);

        dialogo.Find("button.mud-button-filled").Click();

        sender.EsperarVendaEnviada();
        Assert.Null(sender.FuncionarioEnviado);
    }

    /// <summary>
    /// Controle positivo: quando o usuário logado está na lista, ele é o pré-selecionado — a
    /// asserção de "vazio" acima não passa por vacuidade (o seletor não fica sempre vazio).
    /// </summary>
    [Fact]
    public async Task Vendedor_preselecionado_e_o_funcionario_do_usuario_logado()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        var sender = new SenderQueRecusaVenda(falhar: false, usuarioLogadoNaLista: true);
        ctx.Services.AddSingleton<ISender>(sender);
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var (_, dialogo) = RenderDialogo(ctx);

        dialogo.Find("button.mud-button-filled").Click();

        sender.EsperarVendaEnviada();
        Assert.Equal(SenderQueRecusaVenda.FuncionarioDoUsuarioLogado, sender.FuncionarioEnviado);
    }

    /// <summary>
    /// No plano Grátis o Fiado não existe na tabela de planos. A opção continua visível (a
    /// convenção do projeto é não esconder funcionalidade), mas fica <b>desabilitada</b> — e o
    /// servidor recusa de qualquer forma (<c>ExigirModulosDosEfeitosDaVendaAsync</c>), porque a
    /// UI sozinha não é limite de segurança.
    /// </summary>
    [Fact]
    public async Task Plano_gratis_desabilita_fiado_na_venda()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderQueRecusaVenda(falhar: false));
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var (_, dialogo) = RenderDialogo(ctx, PlanoAssinatura.Gratis);

        // A modal renderiza as opções de forma de pagamento; Fiado é a única que depende do plano.
        var fiado = dialogo.FindComponents<MudSelectItem<FormaPagamento>>()
            .Single(i => i.Instance.Value == FormaPagamento.Fiado);

        Assert.True(fiado.Instance.Disabled);
        Assert.Contains("plano Prata", dialogo.Markup, StringComparison.Ordinal);
    }

    /// <summary>Controle positivo: no Ouro (plano que libera tudo) o Fiado está selecionável.</summary>
    [Fact]
    public async Task Plano_ouro_permite_fiado_na_venda()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderQueRecusaVenda(falhar: false));
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var (_, dialogo) = RenderDialogo(ctx, PlanoAssinatura.Ouro);

        var fiado = dialogo.FindComponents<MudSelectItem<FormaPagamento>>()
            .Single(i => i.Instance.Value == FormaPagamento.Fiado);

        Assert.False(fiado.Instance.Disabled);
    }

    /// <summary>
    /// O empréstimo de vasilhame é do plano Prata+. No Grátis o switch aparece (não se esconde
    /// funcionalidade) mas fica desabilitado — e o servidor recusa a venda com item de empréstimo.
    /// </summary>
    [Fact]
    public async Task Plano_gratis_desabilita_emprestimo_de_vasilhame_na_venda()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderQueRecusaVenda(falhar: false, controlaVasilhame: true));
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var (_, dialogo) = RenderDialogo(ctx, PlanoAssinatura.Gratis);

        var emprestimo = dialogo.FindComponents<MudSwitch<bool>>()
            .Single(x => x.Markup.Contains("É empréstimo", StringComparison.Ordinal));

        Assert.True(emprestimo.Instance.Disabled);
    }

    /// <summary>Controle positivo: no Ouro o switch de empréstimo fica habilitado.</summary>
    [Fact]
    public async Task Plano_ouro_permite_emprestimo_de_vasilhame_na_venda()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderQueRecusaVenda(falhar: false, controlaVasilhame: true));
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var (_, dialogo) = RenderDialogo(ctx, PlanoAssinatura.Ouro);

        var emprestimo = dialogo.FindComponents<MudSwitch<bool>>()
            .Single(x => x.Markup.Contains("É empréstimo", StringComparison.Ordinal));

        Assert.False(emprestimo.Instance.Disabled);
    }

    /// <summary>
    /// Renderiza o diálogo dentro de um <c>MudDialogProvider</c> real (é ele que fornece o
    /// <see cref="IMudDialogInstance"/> por cascata). O cliente inicial é pré-selecionado para que
    /// "Registrar Venda" fique habilitado — sem cliente a modal abre com a configuração bloqueada.
    /// </summary>
    private static (IRenderedComponent<DialogHost> Provider, IRenderedComponent<NovaVendaDialog> Dialogo) RenderDialogo(
        BunitContext ctx, PlanoAssinatura plano = PlanoAssinatura.Ouro)
    {
        // A modal consulta o plano pelo Sender (não pelo IAssinaturaContext), para não tocar o
        // AppDbContext scoped fora do portão do circuito.
        ((SenderQueRecusaVenda)ctx.Services.GetRequiredService<ISender>()).Plano = plano;

        var provider = ctx.Render<DialogHost>();
        var dialogService = ctx.Services.GetRequiredService<IDialogService>();

        var parametros = new DialogParameters<NovaVendaDialog>
        {
            { x => x.ClienteInicialId, SenderQueRecusaVenda.ClienteId },
            { x => x.ProdutoInicialId, SenderQueRecusaVenda.ProdutoId },
        };

        _ = provider.InvokeAsync(() => dialogService.ShowAsync<NovaVendaDialog>("Nova venda", parametros));

        provider.WaitForState(() => provider.Markup.Contains("Registrar Venda", StringComparison.Ordinal), TimeSpan.FromSeconds(5));

        return (provider, provider.FindComponent<NovaVendaDialog>());
    }

    /// <summary>Hospeda o <c>MudDialogProvider</c> (fornece o <see cref="IMudDialogInstance"/>).</summary>
    private sealed class DialogHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MudDialogProvider>(0);
            builder.CloseComponent();
        }
    }

    /// <summary>
    /// <see cref="ISender"/> de teste: responde às consultas de carregamento com um cliente e um
    /// produto válidos (a modal precisa deles para liberar a configuração) e, na gravação, ou lança
    /// a recusa de negócio, ou devolve uma venda registrada.
    /// </summary>
    private sealed class SenderQueRecusaVenda(bool falhar = true, bool usuarioLogadoNaLista = true, bool controlaVasilhame = false) : ISender
    {
        public static readonly Guid ClienteId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        public static readonly Guid ProdutoId = Guid.Parse("33333333-3333-3333-3333-333333333333");

        /// <summary>Primeiro da lista (fora do turno), e o funcionário do usuário logado.</summary>
        public static readonly Guid FuncionarioForaDoTurno = Guid.Parse("77777777-7777-7777-7777-777777777777");

        public static readonly Guid FuncionarioDoUsuarioLogado = Guid.Parse("88888888-8888-8888-8888-888888888888");

        private readonly TaskCompletionSource _vendaEnviada = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Quantas vezes o handler de registro de venda foi acionado (prova que o clique enviou).</summary>
        public int VendasTentadas { get; private set; }

        /// <summary>Funcionário que a modal enviou no comando de venda.</summary>
        public Guid? FuncionarioEnviado { get; private set; }

        /// <summary>Plano que a modal enxerga ao montar o seletor de forma de pagamento.</summary>
        public PlanoAssinatura Plano { get; set; } = PlanoAssinatura.Ouro;

        public void EsperarVendaEnviada() =>
            Assert.True(_vendaEnviada.Task.Wait(TimeSpan.FromSeconds(5)), "A modal não enviou a venda.");

        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A modal usa as sobrecargas IQuery e ICommand.");

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default)
        {
            if (command is RegistrarVendaCommand venda)
            {
                VendasTentadas++;
                FuncionarioEnviado = venda.FuncionarioId;
                _vendaEnviada.TrySetResult();

                return falhar
                    ? throw new InvalidOperationException(MensagemDeNegocio)
                    : ValueTask.FromResult((TResponse)(object)new RegistrarVendaResult(Guid.NewGuid(), ClienteId, 100m, 20m));
            }

            throw new NotSupportedException($"Comando não esperado no teste: {command.GetType().Name}.");
        }

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            switch (query)
            {
                case ListarProdutosQuery:
                    return ValueTask.FromResult((TResponse)(object)new List<ProdutoListItem>
                    {
                        new(ProdutoId, "Gás 13kg", TipoProduto.Gas, 100m, 80m, 90m, 5, 1, false, true, controlaVasilhame, 0, 0, 0),
                    });

                case ObterClienteParaVendaQuery:
                    return ValueTask.FromResult((TResponse)(object)new ClienteSugestao(
                        ClienteId, "Cliente Teste", "(11) 90000-0000", "Rua Teste, 100", 0m, 0m));

                case ObterMinhaAssinaturaQuery:
                    return ValueTask.FromResult((TResponse)(object)new MinhaAssinaturaResult(
                        false, Plano, StatusAssinatura.Ativa, null, 0m, false));

                case ObterPrecosPersonalizadosQuery:
                    return ValueTask.FromResult((TResponse)(object)new Dictionary<Guid, decimal>());

                // Fora do turno vem primeiro (a ordenação real põe quem está no turno no topo, e o
                // usuário logado pode não estar em turno) — a modal não pode pré-selecionar por posição.
                case RevendaApp.Web.Features.Despesas.Funcionarios.ListarFuncionariosQuery:
                    return ValueTask.FromResult((TResponse)(object)new List<RevendaApp.Web.Features.Despesas.Funcionarios.FuncionarioListItem>
                    {
                        new(FuncionarioForaDoTurno, "Bruno Fora do Turno", "Atendente", null, null, null, true),
                        new(FuncionarioDoUsuarioLogado, "Ana Logada", "Atendente", null, null, null, true,
                            EhUsuarioAtual: usuarioLogadoNaLista),
                    });

                default:
                    throw new NotSupportedException($"Consulta não esperada no teste: {query.GetType().Name}.");
            }
        }

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A modal só usa o Send tipado.");

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamCommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}