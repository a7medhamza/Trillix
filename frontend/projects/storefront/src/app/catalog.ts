// What the public API returns (see StorefrontContracts.cs). Images are file names served under /media/products.
export interface StoreInfo {
  name: string;
  slug: string;
  logo: string | null;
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
  /** The secret in the link to the order's page. */
  trackingToken: string;
  emailSent: boolean;
}

/** What the tracking link shows: GET /api/stores/{slug}/orders/{token}. */
export interface TrackedOrder {
  number: number;
  status: 'New' | 'Confirmed' | 'Shipped' | 'Delivered' | 'Cancelled';
  canCancel: boolean;
  total: number;
  createdAt: string;
  lines: { productName: string; unitPrice: number; quantity: number; lineTotal: number }[];
}

export const imageUrl =(fileName: string) => `/media/products/${encodeURIComponent(fileName)}`;
