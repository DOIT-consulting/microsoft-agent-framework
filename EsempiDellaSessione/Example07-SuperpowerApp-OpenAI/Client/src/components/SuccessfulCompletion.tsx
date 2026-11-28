import React, { useEffect } from 'react';
import confetti from 'canvas-confetti';
import './SuccessfulCompletion.css';

interface SuccessfulCompletionProps {
  receipt: ReceiptConfirmation;
}

export interface ReceiptConfirmation {
  destination: string;
  pnr: string;
  transactionId: string;
}

export const SuccessfulCompletion: React.FC<SuccessfulCompletionProps> = ({receipt}) => {
  useEffect(() =>
  {
    confetti({
      particleCount: 200,
      angle: 75,
      spread: 180,
      origin: {
        y: 0.8
      }
    })
  });

  return (
    <div className="simple-card success-card">
      <h2>Si va a {receipt.destination}!</h2>
      <div className="reservation-reference">
        <strong>PNR:</strong> <span>{receipt.pnr}</span>
        <strong>Transaction ID:</strong> <span>{receipt.transactionId}</span>
      </div>
    </div>
  );
};
