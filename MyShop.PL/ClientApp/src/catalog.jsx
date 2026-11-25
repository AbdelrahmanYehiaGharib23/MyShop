import { hydrateRoot } from 'react-dom/client';

function ProductCard({ product }) {
  const ratingText = product.reviewCount === 0
    ? 'No reviews yet'
    : `Rated ${product.averageRatingText} out of 5 from ${product.reviewCount} reviews`;

  return (
    <article
      className="store-product-card store-fade-in"
      data-product-card=""
      data-product-name={product.name}
      data-product-category={product.categoryName}
      data-product-id={product.id}
      data-product-price={product.formattedPrice}
      data-product-amount={product.price}
      data-product-image={product.imageUrl}
      data-product-details-url={product.detailsUrl}
      data-add-to-cart-url={product.addToCartUrl}
    >
      <div className="store-product-media">
        <button
          type="button"
          className="wishlist-button"
          aria-label={`Add ${product.name} to favorites`}
          data-wishlist-button=""
          data-product-id={product.id}
          data-product-name={product.name}
          data-product-category={product.categoryName}
          data-product-price={product.formattedPrice}
          data-product-image={product.imageUrl}
          data-product-amount={product.price}
          data-product-details-url={product.detailsUrl}
          data-add-to-cart-url={product.addToCartUrl}
        >
          <i className="far fa-heart"></i>
        </button>
        {product.imageUrl ? (
          <img
            src={product.imageUrl}
            alt={product.name}
            width="640"
            height="480"
            loading="lazy"
            decoding="async"
          />
        ) : (
          <div className="store-product-fallback">
            <span className="placeholder-illustration" aria-hidden="true">
              <span className="placeholder-screen"></span>
              <span className="placeholder-base"></span>
              <span className="placeholder-spark one"></span>
              <span className="placeholder-spark two"></span>
            </span>
          </div>
        )}
        <span className="product-category-badge" data-no-translate="">{product.categoryName}</span>
      </div>

      <div className="store-product-body">
        <div className="store-rating" aria-label={ratingText}>
          {Array.from({ length: 5 }, (_, index) => {
            const star = index + 1;
            const starClass = product.averageRating >= star
              ? 'fas fa-star'
              : product.averageRating >= star - 0.5
                ? 'fas fa-star-half-alt'
                : 'far fa-star';

            return <i key={star} className={starClass} aria-hidden="true"></i>;
          })}
          <span>{product.reviewCount === 0 ? 'No reviews' : `${product.averageRatingText} (${product.reviewCount})`}</span>
        </div>
        <h3 className="store-product-title" data-no-translate="">{product.name}</h3>
        <p className="store-product-subtitle">
          {product.categoryName.trim()
            ? `Explore the ${product.categoryName} collection.`
            : 'Explore this product in our catalog.'}
        </p>
        <div className="store-product-meta">
          <span className="store-price">{product.formattedPrice}</span>
          <span>{product.categoryName}</span>
        </div>
        <div className="store-product-actions">
          <form action={product.addToCartUrl} method="post" className="store-cart-form">
            <input type="hidden" name="__RequestVerificationToken" value={product.antiForgeryToken} />
            <input type="hidden" name="productId" value={product.id} />
            <input type="hidden" name="quantity" value="1" />
            <button type="submit" className="store-button-primary">
              <i className="fas fa-cart-plus"></i>
              <span>Add to Cart</span>
            </button>
          </form>
          <a href={product.detailsUrl} className="store-button-secondary store-details-button">
            <i className="fas fa-eye"></i>
            <span>View Details</span>
          </a>
        </div>
      </div>
    </article>
  );
}

function ProductGrid({ products }) {
  return products.map(product => (
    <ProductCard key={product.id} product={product} />
  ));
}

const catalog = document.querySelector('[data-react-product-grid]');

if (catalog) {
  try {
    const products = JSON.parse(catalog.dataset.products || '[]');
    hydrateRoot(catalog, <ProductGrid products={products} />);
  } catch (error) {
    console.error('The store catalog could not be initialized.', error);
  }
}
