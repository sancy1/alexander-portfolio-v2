// File: internal/security/jwks.go
// Purpose: JWKS fetching + RSA public key cache for RS256 JWT verification (S42/M-07).

package security

import (
	"crypto/rsa"
	"encoding/base64"
	"encoding/json"
	"fmt"
	"math/big"
	"net/http"
	"sync"
	"time"
)

const jwksCacheTTL = time.Hour

type jwksKey struct {
	Kty string `json:"kty"`
	Kid string `json:"kid"`
	Use string `json:"use"`
	Alg string `json:"alg"`
	N   string `json:"n"`
	E   string `json:"e"`
}

type jwksDocument struct {
	Keys []jwksKey `json:"keys"`
}

var (
	jwksMu        sync.RWMutex
	jwksKeys      map[string]*rsa.PublicKey
	jwksFetchedAt time.Time
)

// rsaPublicKeyForKid returns the RSA public key for the given kid, fetching
// and caching the JWKS document. Returns nil when the kid is unknown.
func rsaPublicKeyForKid(jwksURL, kid string) (*rsa.PublicKey, error) {
	jwksMu.RLock()
	if jwksKeys != nil && time.Since(jwksFetchedAt) < jwksCacheTTL {
		key, ok := jwksKeys[kid]
		jwksMu.RUnlock()
		if ok {
			return key, nil
		}
		return nil, fmt.Errorf("unknown signing key kid %q", kid)
	}
	jwksMu.RUnlock()

	return refreshJWKS(jwksURL, kid)
}

func refreshJWKS(jwksURL, kid string) (*rsa.PublicKey, error) {
	jwksMu.Lock()
	defer jwksMu.Unlock()

	// Another goroutine may have refreshed while we waited.
	if jwksKeys != nil && time.Since(jwksFetchedAt) < jwksCacheTTL {
		if key, ok := jwksKeys[kid]; ok {
			return key, nil
		}
		return nil, fmt.Errorf("unknown signing key kid %q", kid)
	}

	client := &http.Client{Timeout: 10 * time.Second}
	resp, err := client.Get(jwksURL)
	if err != nil {
		return nil, fmt.Errorf("jwks fetch failed: %w", err)
	}
	defer resp.Body.Close()
	if resp.StatusCode != http.StatusOK {
		return nil, fmt.Errorf("jwks fetch status %d", resp.StatusCode)
	}

	var doc jwksDocument
	if err := json.NewDecoder(resp.Body).Decode(&doc); err != nil {
		return nil, fmt.Errorf("jwks decode failed: %w", err)
	}

	keys := make(map[string]*rsa.PublicKey, len(doc.Keys))
	for _, k := range doc.Keys {
		if k.Kty != "RSA" || k.N == "" || k.E == "" {
			continue
		}
		nBytes, err := base64.RawURLEncoding.DecodeString(k.N)
		if err != nil {
			continue
		}
		eBytes, err := base64.RawURLEncoding.DecodeString(k.E)
		if err != nil {
			continue
		}
		n := new(big.Int).SetBytes(nBytes)
		e := new(big.Int).SetBytes(eBytes)
		if e.BitLen() > 32 {
			continue
		}
		keys[k.Kid] = &rsa.PublicKey{N: n, E: int(e.Int64())}
	}

	jwksKeys = keys
	jwksFetchedAt = time.Now()

	key, ok := keys[kid]
	if !ok {
		return nil, fmt.Errorf("unknown signing key kid %q", kid)
	}
	return key, nil
}
