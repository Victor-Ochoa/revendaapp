using FluentValidation;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

public sealed class CriarVeiculoCommandValidator : AbstractValidator<CriarVeiculoCommand>
{
    public CriarVeiculoCommandValidator()
    {
        RuleFor(x => x.Placa).NotEmpty().WithMessage("Informe a placa do veículo.").MaximumLength(10);
        RuleFor(x => x.Modelo).NotEmpty().WithMessage("Informe o modelo do veículo.").MaximumLength(120);
        RuleFor(x => x.MesVencimentoIpva)
            .InclusiveBetween(1, 12).WithMessage("O mês do IPVA deve estar entre 1 e 12.");
        RuleFor(x => x.Ano)
            .InclusiveBetween(1900, DateTime.Now.Year + 1)
            .When(x => x.Ano.HasValue)
            .WithMessage("O ano do veículo é inválido.");
        RuleFor(x => x.Observacao).MaximumLength(500);
    }
}

public sealed class EditarVeiculoCommandValidator : AbstractValidator<EditarVeiculoCommand>
{
    public EditarVeiculoCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Placa).NotEmpty().WithMessage("Informe a placa do veículo.").MaximumLength(10);
        RuleFor(x => x.Modelo).NotEmpty().WithMessage("Informe o modelo do veículo.").MaximumLength(120);
        RuleFor(x => x.MesVencimentoIpva)
            .InclusiveBetween(1, 12).WithMessage("O mês do IPVA deve estar entre 1 e 12.");
        RuleFor(x => x.Ano)
            .InclusiveBetween(1900, DateTime.Now.Year + 1)
            .When(x => x.Ano.HasValue)
            .WithMessage("O ano do veículo é inválido.");
        RuleFor(x => x.Observacao).MaximumLength(500);
    }
}