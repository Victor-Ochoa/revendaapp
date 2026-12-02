using FluentValidation;

namespace RevendaApp.Web.Features.Despesas.Lancar;

public sealed class RegistrarDespesaCommandValidator : AbstractValidator<RegistrarDespesaCommand>
{
    public RegistrarDespesaCommandValidator()
    {
        RuleFor(x => x.Descricao).NotEmpty().WithMessage("Informe a descrição da despesa.").MaximumLength(300);
        RuleFor(x => x.TipoDespesaId).NotEmpty().WithMessage("Selecione o tipo de despesa.");
        RuleFor(x => x.Valor).GreaterThan(0).WithMessage("O valor da despesa deve ser maior que zero.");
        RuleFor(x => x.Observacao).MaximumLength(500);
    }
}

public sealed class EditarDespesaCommandValidator : AbstractValidator<EditarDespesaCommand>
{
    public EditarDespesaCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Descricao).NotEmpty().WithMessage("Informe a descrição da despesa.").MaximumLength(300);
        RuleFor(x => x.TipoDespesaId).NotEmpty().WithMessage("Selecione o tipo de despesa.");
        RuleFor(x => x.Valor).GreaterThan(0).WithMessage("O valor da despesa deve ser maior que zero.");
        RuleFor(x => x.Observacao).MaximumLength(500);
    }
}