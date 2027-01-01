// 'loading' | 'claimable' | 'pending' | 'claimed' | 'noApi' | 'unknown' for a public listing.
import { useEffect, useState } from 'react';
import { claimService } from '../../services/claimService';
import { isMissingEndpoint } from '../../utils/claims';

export function useClaimState(listingId) {
  const [state, setState] = useState('loading');

  useEffect(() => {
    let alive = true;
    setState('loading');
    claimService.listingStatus(listingId)
      .then((s) => alive && setState(s.claimed ? 'claimed' : s.pending ? 'pending' : 'claimable'))
      .catch((error) => alive && setState(isMissingEndpoint(error) ? 'noApi' : 'unknown'));
    return () => { alive = false; };
  }, [listingId]);

  return state;
}
