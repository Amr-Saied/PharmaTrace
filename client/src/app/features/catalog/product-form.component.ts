import { Component, OnInit, inject, input, output } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { FocusFirstDirective } from '@shared/focus-first/focus-first.directive';
import { ProblemComponent } from '@shared/problem/problem.component';
import { Product, ProductDetails, maximumBoxesPerCarton } from './catalog.model';

/** Adds a product, or changes one when "product" is set. */
@Component({
  selector: 'pt-product-form',
  imports: [
    FocusFirstDirective,
    MatFormFieldModule,
    MatInputModule,
    ProblemComponent,
    ReactiveFormsModule,
  ],
  template: `
    <form class="pt-form" [formGroup]="form" (ngSubmit)="save()">
      <mat-form-field appearance="outline">
        <mat-label>Product name</mat-label>
        <input matInput ptFocusFirst formControlName="name" maxlength="200" autocomplete="off" />
        <mat-hint>With strength and pack size, like Demorin 250 mg, 20 tablets</mat-hint>
        <mat-error>Write the product name</mat-error>
      </mat-form-field>
      <mat-form-field appearance="outline" subscriptSizing="dynamic">
        <mat-label>GTIN</mat-label>
        <input
          matInput
          formControlName="gtin"
          inputmode="numeric"
          maxlength="14"
          autocomplete="off"
          [readonly]="product()?.hasBatches ?? false"
        />
        <mat-hint>{{
          product()?.hasBatches
            ? 'It cannot change, because this product already had a batch'
            : 'The 13 or 14 digits of the product barcode'
        }}</mat-hint>
        <mat-error>A GTIN has 13 or 14 digits</mat-error>
      </mat-form-field>
      <mat-form-field appearance="outline" subscriptSizing="dynamic">
        <mat-label>Boxes per carton</mat-label>
        <input
          matInput
          type="number"
          formControlName="boxesPerCarton"
          min="1"
          [max]="maximumBoxesPerCarton"
          autocomplete="off"
        />
        <mat-hint>A change counts for the cartons you open after it</mat-hint>
        <mat-error>Write a number from 1 to {{ maximumBoxesPerCarton }}</mat-error>
      </mat-form-field>

      <pt-problem [text]="problem()" />
      <div class="pt-actions">
        <button type="submit" class="pt-button-main" [attr.aria-disabled]="sending()">
          Save product
        </button>
        <button type="button" class="pt-button" (click)="cancelled.emit()">Cancel</button>
      </div>
    </form>
  `,
})
export class ProductFormComponent implements OnInit {
  readonly product = input<Product>();
  readonly problem = input.required<string>();
  readonly sending = input.required<boolean>();
  readonly saved = output<ProductDetails>();
  readonly cancelled = output();

  protected readonly maximumBoxesPerCarton = maximumBoxesPerCarton;
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    gtin: ['', [Validators.required, Validators.pattern(/^\d{13,14}$/)]],
    boxesPerCarton: [
      50,
      [Validators.required, Validators.min(1), Validators.max(maximumBoxesPerCarton)],
    ],
  });

  ngOnInit(): void {
    const product = this.product();
    if (product) {
      this.form.setValue({
        name: product.name,
        gtin: product.gtin,
        boxesPerCarton: product.boxesPerCarton,
      });
    }
  }

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.saved.emit(this.form.getRawValue());
  }
}
