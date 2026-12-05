namespace Catalog.Products.Features.GetProductById;



internal class GetProductByIdHandler(CatalogdbContext dbContext) : IQueryHandler<GetProductByIdQuery, GetProductByIdResult>
{
    public async Task<GetProductByIdResult> Handle(GetProductByIdQuery query, CancellationToken cancellationToken)
    {
        var product = await dbContext.Products
            .SingleOrDefaultAsync(p => p.Id == query.Id);

        if (product == null)
        {
            throw new ProductNotFoundException(query.Id);
        }
        var productDto = product.Adapt<ProductDto>();

        return new GetProductByIdResult(productDto);

    }
}
