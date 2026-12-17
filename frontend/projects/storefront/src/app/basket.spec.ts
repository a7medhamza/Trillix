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

  it("brings lines in step with the store's current products and says what changed", () => {
    basket.add(book, 3);
    basket.add(map, 2);
    basket.add({ ...map, productId: 'p3', productSlug: 'gone', name: 'Gone' });
    const notes = basket.reconcile(new Map([
      ['p1', { ...book, price: 0.15, stockQuantity: 2 }],
      ['p2', undefined], // couldn't be checked: kept as it was
      ['p3', null],
    ]));
    expect(basket.lines().map((l) => `${l.productSlug}×${l.quantity}@${l.price}`)).toEqual(['book×2@0.15', 'map×2@0.2']);
    expect(notes).toEqual([
      'Only 2 of “Book” left: your quantity was lowered.',
      'The price of “Book” changed from 0.10 to 0.15.',
      '“Gone” is no longer sold and was removed.',
    ]);
    expect(basket.reconcile(new Map([['p2', { ...map, stockQuantity: 0 }]]))).toEqual(['“Map” is out of stock and was removed.']);
    expect(basket.lines().map((l) => l.productSlug)).toEqual(['book']);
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
