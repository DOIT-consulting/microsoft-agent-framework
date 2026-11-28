import React, { useState } from 'react';
import './ApproveTrip.css';

interface ApproveTripProps {
  suggestions: TripSuggestion[];
  onApproveTripSuggestionIndex: (approvedTripIndex: number) => void;
}

export interface TripSuggestion {
  departureLocation: string;
  destinationLocation: string;
  destinationCountry: string;
  departureDate: string;
  arrivalDate: string;
  checkoutDate: string;
  airlineCompany: string;
  flightCode: string;
  hotelName: string;
  roomName: string;
  totalPrice: Money;
}

export interface Money {
  currency: string,
  amount: number
}

export const ApproveTrip: React.FC<ApproveTripProps> = ({
  suggestions,
  onApproveTripSuggestionIndex: onApproveTripIndex,
}) => {
  const [approvedTripIndex, setApprovedTripIndex] = useState(-1);

  return (
    <div className={`trip-cards-grid cards-${Math.min(suggestions.length, 3)}`}>
      {suggestions.map((suggestion, index) => {
        return (
          <button
            key={index}
            className="trip-card"
            data-selected={approvedTripIndex === index}
            disabled={approvedTripIndex >= 0}
            onClick={_ => approveTripIndex(index)}
            title={`Clicca per approvare ${suggestion.destinationLocation}`}
          >
            <div className="trip-card-image-wrapper">
              <img
                src={getCityImage(suggestion.destinationLocation)}
                alt={suggestion.destinationLocation}
                className="trip-card-image"
                loading="lazy"
                onError={(e) => {
                  (e.target as HTMLImageElement).src = '/cities/default.jpg';
                }}
              />
              <div className="trip-card-destination">
                <h4>{suggestion.destinationCountry}</h4>
                <h3>{suggestion.destinationLocation}</h3>
              </div>
            </div>

            <div className="trip-card-duration">
              <span>Partenza il {formatDate(suggestion.departureDate)}</span>
              <span>{calculateNights(suggestion.departureDate, suggestion.checkoutDate)} notti</span>
            </div>

            <div className="trip-card-body">
              <div className="trip-card-row">
                <span className="micro-tag">VOLO</span>
                <div className="trip-row-info">
                  <span className="trip-row-title">{suggestion.airlineCompany}</span>
                  <span className="trip-row-sub">
                    &#9992; {suggestion.flightCode}
                    <br />
                    Partenza: {suggestion.departureLocation} il {formatDateTime(suggestion.departureDate)}
                    <br />
                    Arrivo: {suggestion.destinationLocation} il {formatDateTime(suggestion.arrivalDate)}
                  </span>
                </div>
              </div>

              <div className="trip-card-row">
                <span className="micro-tag">HOTEL</span>
                <div className="trip-row-info">
                  <span className="trip-row-title">{suggestion.hotelName}</span>
                  <span className="trip-row-sub">{suggestion.roomName}</span>
                </div>
              </div>
            </div>

            <div className="btn-card-select">
                <span>{getCallToAction(index)} {suggestion.destinationLocation}</span>
                <span>{suggestion.totalPrice.currency || 'EUR'} {suggestion.totalPrice.amount.toFixed(2)}</span>
            </div>
          </button>
        );
      })}
    </div>
  );

  function approveTripIndex(index: number) {
    setApprovedTripIndex(index);
    onApproveTripIndex(index);
  }

  function getCallToAction(index: number) {
    if (approvedTripIndex >= 0) {
      return approvedTripIndex === index ? 'Hai scelto' : '';
    } else {
      return 'Scegli';
    }
  }

  function getCityImage(city: string): string {
    const normalized = (city || '').toLowerCase().trim().replace(/\s/gi, '-');
    return `/cities/${normalized}.jpg`;
  }

  function formatDate(isoDate?: string): string {
    if (!isoDate) return '--';
    try {
      return new Date(isoDate).toLocaleDateString();
    } catch {
      return isoDate;
    }
  }

  function formatDateTime(isoDate?: string): string {
    if (!isoDate) return '--';
    try {
      return `${new Date(isoDate).toLocaleDateString()} ${new Date(isoDate).toLocaleTimeString().substring(0, 5)}`;
    } catch {
      return isoDate;
    }
  }

  function calculateNights(dep?: string, arr?: string): string {
    if (!dep || !arr) return '--';
    try {
      const d1 = new Date(dep).getTime();
      const d2 = new Date(arr).getTime();
      const diff = Math.round((d2 - d1) / (1000 * 60 * 60 * 24));
      return diff.toString();
    } catch {
      return '--';
    }
  }

};
