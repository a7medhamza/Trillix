import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Basket, BasketProduct } from './basket';

const book: BasketProduct = { productId: 'p1', productSlug: 'book', name: 'Book', price: 0.1, image: null, stockQuantity: 3 };
const map: BasketProduct = { productId: 'p2', productSlug: 'map', name: 'Map', price: 0.2, image: 'm.png', stockQuantity: 10 };

describe('Basket', () => {
  let basket: Basket;
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [{ provide: PLATFORM_ID, useValue: 'browser' }] });
    basket = TestBed.inject(Basket);
    basket.open('shop');
  });

  it('adds products, adds up quantities of the same product, and never goes over the stock', () => {
    basket.add(book);
    basket.add(map, 2);
    expect(basket.add(book, 5)).toBe(3);
    expect(basket.lines().map((l) => `${l.productSlug}×${l.quantity}`)).toEqual(['book×3', 'map×2']);
    expect(basket.count()).toBe(5);
    expect(basket.total()).toBe(0.7); // 3 × 0.10 + 2 × 0.20, without floating-point noise
  });

  it('keeps one basket per store in localStorage', () => {
    basket.add(book, 2);
    basket.open('other');
    expect(basket.count()).toBe(0);
    basket.add(map);
    basket.open('shop');
    expect(basket.lines().map((l) => l.productSlug)).toEqual(['book']);
    expect(JSON.parse(localStorage.getItem('trillix.basket.other')!)[0].productSlug).toBe('map');
  });

  it('changes and removes lines', () => {
    basket.add(book);
    basket.add(map);
    basket.setQuantity('p2', 99);
    expect(basket.lines()[1].quantity).toBe(10);
    basket.setQuantity('p1', 0);
    expect(basket.lines().map((l) => l.productId)).toEqual(['p2']);
    basket.clear();
    expect(basket.count()).toBe(0);
  });

  it('ignores storage that is not a valid basket', () => {
    localStorage.setItem('trillix.basket.broken', '{not json');
    basket.open('broken');
    expect(basket.lines()).toEqual([]);
    localStorage.setItem('trillix.basket.edited', JSON.stringify([{ productId: 'x', quantity: -4 }, { ...book, quantity: 1, maxQuantity: 3 }]));
    basket.open('edited');
    expect(basket.lines().length).toBe(1);
  });
});
