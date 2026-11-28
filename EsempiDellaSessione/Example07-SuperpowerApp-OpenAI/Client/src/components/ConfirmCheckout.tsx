import React, { useState } from 'react';
import './ConfirmCheckout.css';

interface ConfirmCheckoutProps {
  request: ConfirmCheckoutRequest;
  onConfirmCheckout: (confirmed: boolean) => void;
}

export interface ConfirmCheckoutRequest {
  destination: string;
  totalPriceAmount: number;
  totalPriceCurrency: string;
}

export const ConfirmCheckout: React.FC<ConfirmCheckoutProps> = ({ request, onConfirmCheckout }) => {
  const [isDisabled, setIsDisabled] = useState(false);
  
  return (
    <div className="simple-card checkout-card">
      <form onSubmit={e => { e.preventDefault(); confirmCheckout(true); }}>
        <h2>Checkout: viaggio a {request.destination}</h2>
        <div className="checkout-layout">
          <div>
            <div>
              <input type="radio" id="paypal" name="payment-method" className="payment-method" required disabled={isDisabled} /> <label htmlFor="paypal">Paypal</label>
            </div>
            <div>
              <input type="radio" id="credit-card" name="payment-method" className="payment-method" required disabled={isDisabled} /> <label htmlFor="credit-card">Carta di credito</label>
            </div>
          </div>
          <div>
            <button className="cancel-checkout" type="button" onClick={_ => confirm('Sicuro di voler annullare?') ? confirmCheckout(false) : void (0)} disabled={isDisabled}>Annulla</button>
            <button className="confirm-checkout" type="submit" disabled={isDisabled}>Paga {request.totalPriceCurrency} {request.totalPriceAmount.toFixed(2)}</button>
          </div>
        </div>
      </form>
    </div>
  );

  function confirmCheckout(confirmation: boolean) {
    setIsDisabled(true);
    onConfirmCheckout(confirmation);
    return false;
  }
};
