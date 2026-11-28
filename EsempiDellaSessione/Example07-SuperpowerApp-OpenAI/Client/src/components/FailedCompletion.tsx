import React from 'react';
import './FailedCompletion.css';

interface FailedCompletionProps {
  error: string;
}

export const FailedCompletion: React.FC<FailedCompletionProps> = ({error}) => {
  return (
    <div className="simple-card failed-card">
      <span>{error}</span>
    </div>
  );
};
