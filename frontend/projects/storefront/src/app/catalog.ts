// What the public API returns (see StorefrontContracts.cs). Images are file names served under /media/products.
export interface StoreInfo {
  name: string;
  slug: string;
}

export interface StoreProduct {
  id: string;
  slug: string;
  name: string;
  price: number;
  stockQuantity: number;
  image: string | null;
}

export interface StoreProductPage {
  items: StoreProduct[];
  total: number;
  page: number;
  pageSize: number;
}

export interface StoreProductDetails {
  id: string;
  slug: string;
  name: string;
  description: string | null;
  price: number;
  stockQuantity: number;
  images: string[];
}

export const storeUrl = (slug: string) => `/api/stores/${encodeURIComponent(slug)}`;
/** What POST /api/stores/{slug}/orders answers. */
export interface PlacedOrder {
  number: number;
  total: number;
}

export const imageUrl =(fileName: string) => `/media/products/${encodeURIComponent(fileName)}`;
